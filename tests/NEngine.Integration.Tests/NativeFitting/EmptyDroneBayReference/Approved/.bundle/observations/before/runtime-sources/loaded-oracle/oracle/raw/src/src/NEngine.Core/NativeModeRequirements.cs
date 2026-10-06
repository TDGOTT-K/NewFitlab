namespace NEngine.Core;

public sealed record NativeModeActivation(string ModuleId,int EffectId,long ActivationSequence,long StartedAtUs,long DueAtUs);
public sealed record NativeModeRequirementResult(string ShipId,int RequiredEffectId,string State,
    IReadOnlyList<string> RegisteredModules,IReadOnlyList<NativeModeActivation> ActiveSources);

/// <summary>Source-bound prerequisites over the existing paid mode lifecycle, not ability.Active or hull names.</summary>
public static class NativeModeRequirements
{
    public const string RuleVersion="source-bound-paid-mode-requirement-v1";
    public const int SiegeEffectId=6582;
    public static NativeModeRequirementResult Query(WorldState world,string shipId,int requiredEffectId){
        if(string.IsNullOrWhiteSpace(shipId)||requiredEffectId<=0||!world.Ships.Any(s=>s.Id==shipId)
            ||world.NativeGraphBeforeSequence is {} cursor&&(cursor<=0||cursor>world.EventSequence+1))
            throw new EngineException("MODE_REQUIREMENT_QUERY","Existing ship, positive source effect and valid exclusive event cursor required.");
        var native=world.FittingGraphs.GetValueOrDefault(shipId);
        var modules=(native?.CycleModes.Where(p=>p.Value.EffectId==requiredEffectId).Select(p=>p.Key)??[])
            .Concat(requiredEffectId==NEngine.Core.Dogma.EveBastionInputs.EffectId?native?.Bastions.Keys??Enumerable.Empty<string>():[])
            .Order(StringComparer.Ordinal).ToArray();
        var active=CycleModeRuntime.All(world).Where(c=>c.SourceId==shipId&&modules.Contains(c.AbilityId,StringComparer.Ordinal)&&CycleModeRuntime.ActiveAt(world,c))
            .Select(c=>new NativeModeActivation(c.AbilityId,requiredEffectId,c.ActivationSequence,c.StartedAtUs,c.DueAtUs)).ToArray();
        return new(shipId,requiredEffectId,modules.Length==0?"unregistered":active.Length==0?"inactive":"satisfied",modules,active);
    }
}
