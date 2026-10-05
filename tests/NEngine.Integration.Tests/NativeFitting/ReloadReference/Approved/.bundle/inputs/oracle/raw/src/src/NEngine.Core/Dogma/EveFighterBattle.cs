using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveFighterBattle
{
    public static IReadOnlyDictionary<string,NativeFighterExperiment> ResolvePolicies(EveFitRequest fit,NativeFighterExperiment? fallback,
        IReadOnlyDictionary<string,NativeFighterExperiment>? overrides){
        if(overrides is null||overrides.Count>32||overrides.Any(p=>p.Value is null||!fit.Fighters.Any(f=>f.Id==p.Key)))
            throw new EngineException("NATIVE_FIGHTER_POLICY_MAP","Overrides must name fitted squadron IDs and contain nonnull policies.");
        if(fit.Fighters.Count==0){
            if(fallback is not null||overrides.Count!=0)throw new EngineException("NATIVE_FIGHTER_POLICY","Fighter experiment requires a nonempty roster.");
            return new Dictionary<string,NativeFighterExperiment>();
        }
        if(fallback is not null)NativeFighterRuntime.ValidatePolicy(fallback);
        var policies=new Dictionary<string,NativeFighterExperiment>(StringComparer.Ordinal);
        foreach(var roster in fit.Fighters.OrderBy(f=>f.Id,StringComparer.Ordinal)){
            var policy=overrides.GetValueOrDefault(roster.Id)??fallback
                ??throw new EngineException("EVE_FIGHTER_RUNTIME_REQUIRED","Every fitted squadron needs an explicit policy or carrier fallback.");
            NativeFighterRuntime.ValidatePolicy(policy);
            if(!policies.TryAdd(roster.Id,Wire.Clone(policy)))throw new EngineException("NATIVE_FIGHTER_POLICY_MAP","Squadron IDs must be unique.");
        }
        var shared=policies.Values.First();
        if(policies.Values.Any(p=>p.ControlRangeMeters!=shared.ControlRangeMeters||p.DockRangeMeters!=shared.DockRangeMeters||p.DockRelativeSpeedMetersPerSecond!=shared.DockRelativeSpeedMetersPerSecond))
            throw new EngineException("NATIVE_FIGHTER_BAY_POLICY","Squadrons on one carrier must agree on shared control and docking geometry.");
        return policies;
    }
    public static void Add(SdeStore store,Scenario scenario,string ownerId,EveFitRequest fit,NativeFighterExperiment? fallback,
        IReadOnlyDictionary<string,NativeFighterExperiment>? overrides=null){
        var policies=ResolvePolicies(fit,fallback,overrides??new Dictionary<string,NativeFighterExperiment>());
        var policy=policies.Values.First();var compiled=new EveFitting(store).Compile(fit);var analysis=compiled.Analysis;
        if(analysis.FighterEntities.Values.Any(f=>!f.NativeBattleFamilySupported))
            throw new EngineException("FIGHTER_ROLE_NATIVE_BATTLE_UNSUPPORTED","Static fighter inventory contains a role without native battle admission: "+string.Join(",",analysis.FighterEntities.Values.Where(f=>!f.NativeBattleFamilySupported).Select(f=>f.InstanceId)));
        var index=scenario.Ships.FindIndex(s=>s.Id==ownerId);var owner=scenario.Ships[index];var bay=analysis.FighterBay!;
        owner=owner with{FighterBay=new(bay.CapacityCubicMeters,bay.MaximumSquadrons,policy.ControlRangeMeters,policy.DockRangeMeters,policy.DockRelativeSpeedMetersPerSecond){ClassLimits=bay.ClassLimits}};
        scenario.Ships[index]=owner;
        foreach(var roster in fit.Fighters.OrderBy(f=>f.Id,StringComparer.Ordinal)){
            var binding=new NativeFighterBinding(ownerId,Wire.Clone(roster),compiled.ExportGraph(),analysis.FighterEntities[roster.Id].AbilityMetadata,EveFighterTackle.Compile(store,roster.TypeId),Wire.Clone(policies[roster.Id]));
            if(binding.Experiment.Policy==NativeFighterRuntime.BombPolicy){
                var source=EveFighterBomb.Analyze(store,roster.TypeId);var payload=analysis.FighterBombs[roster.Id].Payload;
                binding=binding with{BombSource=new(source,store.Read("types",source.BombTypeId),payload.TypeSource)};
            }
            var built=NativeFighterRuntime.Build(binding,owner);scenario.Attributes.Objects.Add(built.Attributes);scenario.Ships.Add(built.Ship);
        }
    }
}
