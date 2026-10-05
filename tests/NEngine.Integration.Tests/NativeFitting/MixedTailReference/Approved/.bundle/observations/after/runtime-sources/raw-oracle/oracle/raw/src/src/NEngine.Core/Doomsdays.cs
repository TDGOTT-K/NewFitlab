using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record DoomsdayExperiment(string Policy,double RangeMeters,Dictionary<int,long> Fuel);
public sealed record DoomsdayBinding(EveDoomsdayInput Input,DoomsdayExperiment Experiment);
public sealed record DoomsdayShot(string Id,string SourceId,string TargetId,string ModuleId,long ActivationSequence,long StartedAtUs,long DueAtUs,
    long ImmobileUntilUs,long RestrictedUntilUs,double Damage,DamageProfile Profile,ModeResourcePayment Payment,ScriptExecutionOrigin Origin)
{
    public string Status {get;set;}="pending";
    public long? EndedAtUs {get;set;}
    public long? EndSequence {get;set;}
    public string? Reason {get;set;}
}
public sealed record DoomsdayView(string ShipId,string ModuleId,string Policy,double ExperimentalRangeMeters,Dictionary<int,long> Fuel,
    bool Immobile,bool DepartureAndCloakBlocked,IReadOnlyList<DoomsdayShot> RecentShots)
{
    public bool NativeRangeRuleVerified=>false;
    public bool CheckpointRecoverySupported=>true;
    public int FuelTypeId {get;init;}
    public double FuelUnitsPerActivation {get;init;}
    public long DamageDelayUs {get;init;}
    public long ImmobilityDurationUs {get;init;}
    public long DepartureAndCloakRestrictionDurationUs {get;init;}
    public long? ImmobileUntilUs {get;init;}
    public long? RestrictedUntilUs {get;init;}
    public int OmittedShots {get;init;}
}
public static class Doomsdays
{
    public const string Policy="targeted-native-delay-authored-range-closed-fuel-start-anchored-restrictions-experiment-v1";
    public static DoomsdayBinding? Binding(WorldState w,string id)=>w.DoomsdayBindings.GetValueOrDefault(id);
    public static bool Immobile(WorldState w,string id)=>w.DoomsdayShots.Any(s=>s.SourceId==id&&w.TimeUs<s.ImmobileUntilUs)||w.BeamDoomsdayShots.Any(s=>s.SourceId==id&&w.TimeUs<s.ImmobileUntilUs)||w.TransportDoomsdayShots.Any(s=>s.SourceId==id&&w.TimeUs<s.ImmobileUntilUs);
    public static bool Restricted(WorldState w,string id)=>w.DoomsdayShots.Any(s=>s.SourceId==id&&w.TimeUs<s.RestrictedUntilUs)||w.BeamDoomsdayShots.Any(s=>s.SourceId==id&&w.TimeUs<s.RestrictedUntilUs)||w.TransportDoomsdayShots.Any(s=>s.SourceId==id&&w.TimeUs<s.RestrictedUntilUs);
    public static string? TargetFailure(WorldState w,ShipState source,ShipState? target){
        if(WarpEntry.Pending(w,source.Id) is not null||w.ShipJumps.Any(j=>j.SourceId==source.Id&&j.Status=="preparing"))return "DOOMSDAY_SOURCE_TRAVEL_PENDING";
        if(target is null)return "TARGET_UNAVAILABLE";
        if(source.Id==target.Id)return "SELF_TARGET_FORBIDDEN";
        var native=w.FittingGraphs.GetValueOrDefault(target.Id)?.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="ship");
        return native?.Attributes.GetValueOrDefault(1785)?.Value==1&&target.Defense is not null?null:"DOOMSDAY_NATIVE_CAPITAL_TARGET_REQUIRED";
    }
    public static string? CommandFailure(WorldState w,ShipState s,Intent i,AbilityState? a){
        if(Immobile(w,s.Id)&&i.Kind is "SetVelocity" or "Navigate" or "RequestWarp")return "DOOMSDAY_IMMOBILE";
        if(Restricted(w,s.Id)&&i.Kind=="RequestWarp")return "DOOMSDAY_DEPARTURE_CLOAK_BLOCKED";
        if(Restricted(w,s.Id)&&i.Kind=="ActivateAbility"&&(s.Cloaks.ContainsKey(i.AbilityId??"")||a?.ShipJump is not null))return "DOOMSDAY_DEPARTURE_CLOAK_BLOCKED";
        if(a?.Mechanism=="doomsday"&&i.Kind=="ActivateAbility"&&a.ReadyAtUs>w.TimeUs)return "DOOMSDAY_COOLDOWN";
        if(a?.Mechanism=="doomsday"&&i.Kind=="DeactivateAbility"&&w.DoomsdayShots.Any(j=>j.SourceId==s.Id&&j.ModuleId==a.Id&&j.Status=="pending"))return "DOOMSDAY_PAID_SHOT_NOT_CANCELLABLE";
        return null;
    }
    public static void Initialize(WorldState w,Scenario scenario){
        foreach(var s in scenario.Ships){
            if(s.Doomsday is not {} b){if(s.Abilities.Any(a=>a.Mechanism=="doomsday"))throw new EngineException("DOOMSDAY_BINDING","Native input binding required.");continue;}
            if(b.Experiment.Policy!=Policy||!double.IsFinite(b.Experiment.RangeMeters)||b.Experiment.RangeMeters is <=0 or >1e9
                ||b.Experiment.Fuel is null||b.Experiment.Fuel.Any(p=>p.Key!=b.Input.Parameters.FuelTypeId||p.Value is <0 or >1_000_000_000)
                ||s.Abilities.Count(a=>a.Mechanism=="doomsday"&&a.Id==b.Input.ModuleId)!=1)
                throw new EngineException("DOOMSDAY_BINDING","Explicit bounded native doomsday source, experimental range and closed fuel pool required.");
            w.DoomsdayBindings.Add(s.Id,Wire.Clone(b));w.DoomsdayFuel.Add(s.Id,new(b.Experiment.Fuel));
        }
    }
    public static IReadOnlyList<DoomsdayView> Observe(WorldState w,string team)=>w.DoomsdayBindings.Where(p=>w.Ships.Single(s=>s.Id==p.Key).Team==team)
        .OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>{
            var shots=w.DoomsdayShots.Where(s=>s.SourceId==p.Key).ToArray();var input=p.Value.Input.Parameters;
            return new DoomsdayView(p.Key,p.Value.Input.ModuleId,Policy,p.Value.Experiment.RangeMeters,new(BattleFuelAccounts.Balance(w,p.Key,p.Value.Input.ModuleId,w.DoomsdayFuel.GetValueOrDefault(p.Key)??[])),Immobile(w,p.Key),Restricted(w,p.Key),shots.TakeLast(64).Select(Wire.Clone).ToArray()){
                FuelTypeId=input.FuelTypeId,FuelUnitsPerActivation=input.FuelQuantity,DamageDelayUs=input.DamageDelayUs,
                ImmobilityDurationUs=input.ImmobilityDurationUs,DepartureAndCloakRestrictionDurationUs=input.NoJumpOrCloakDurationUs,
                ImmobileUntilUs=shots.Select(s=>(long?)s.ImmobileUntilUs).Max(),RestrictedUntilUs=shots.Select(s=>(long?)s.RestrictedUntilUs).Max(),
                OmittedShots=Math.Max(0,shots.Length-64)};
        }).ToArray();
}
