using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record TransportDoomsdayExperiment(string Policy,Dictionary<int,long> Fuel);
public sealed record TransportDoomsdayBinding(EveTransportDoomsdayInput Input,TransportDoomsdayExperiment Experiment)
{
    public TransportPlan Plan(long time,Vec3 origin,Vec3 entrance,Vec3 exit)=>TransportDoomsdayPreview.Plan(time,Input.Parameters.WarningDurationUs,
        new(origin,entrance,exit,Input.Parameters.SourceRangeMeters,Input.Parameters.SourceSphereRadiusMeters));
}
public sealed record TransportReceiverOutcome(string EntityId,string EntityKind,TransportExperimentalClass Classification,string ClassificationReason,
    bool Inside,bool Moved,string Reason,Vec3 Before,Vec3? After,Vec3 Velocity,long? WarpRestrictedUntilUs);
public sealed record TransportDoomsdayShot(string Id,string SourceId,string ModuleId,long ActivationSequence,TransportPlan Plan,
    long ImmobileUntilUs,long RestrictedUntilUs,ModeResourcePayment Payment,ScriptExecutionOrigin Origin)
{
    public string Status {get;set;}="pending";
    public string? Reason {get;set;}
    public long? EndedAtUs {get;set;}
    public long? EndSequence {get;set;}
    public IReadOnlyList<TransportReceiverOutcome> Receivers {get;set;}=[];
}
public sealed record TransportWarpRestriction(string ShotId,string SourceId,string ModuleId,string TargetId,long AppliedAtUs,long AppliedSequence,long ExpiresAtUs);
public static class TransportDoomsdays
{
    public const string Policy="transport-native-ships-warning-end-offset-velocity-capital-warp60-shared-neut-closed-fuel-development-v1";
    public static void Initialize(WorldState w,Scenario scene){
        foreach(var s in scene.Ships){
            if(s.TransportDoomsday is not {} b){if(s.Abilities.Any(a=>a.Mechanism=="transportDoomsday"))throw new EngineException("TRANSPORT_BINDING","Transport source required.");continue;}
            var p=b.Input.Parameters;
            if(b.Experiment.Policy!=Policy||b.Input.TypeId!=40634||b.Input.EffectId!=6474||b.Input.Family!="transport"||p.EnergyNeutralizationResistanceAttributeId!=2045
                ||b.Experiment.Fuel is null||b.Experiment.Fuel.Any(k=>k.Key!=p.FuelTypeId||k.Value is <0 or >1_000_000_000)
                ||s.Abilities.Count(a=>a.Mechanism=="transportDoomsday")!=1||!s.Abilities.Any(a=>a.Mechanism=="transportDoomsday"&&a.Id==b.Input.ModuleId))
                throw new EngineException("TRANSPORT_BINDING","One reviewed transport source and explicit closed-fuel runtime policy required.");
            w.TransportDoomsdayBindings.Add(s.Id,Wire.Clone(b));w.TransportDoomsdayFuel.Add(s.Id,new(b.Experiment.Fuel));
            _=TransportWorldReceivers.Capture(w,b.Input);
        }
    }
    public static string? CommandFailure(WorldState w,ShipState ship,AbilityState? a,Intent intent){
        if(a?.Mechanism!="transportDoomsday")return null;
        if(intent.Kind=="DeactivateAbility"&&w.TransportDoomsdayShots.Any(s=>s.SourceId==ship.Id&&s.Status=="pending"))return "TRANSPORT_PAID_SHOT_NOT_CANCELLABLE";
        if(intent.Kind!="ActivateAbility")return null;
        if(a.ReadyAtUs>w.TimeUs)return "TRANSPORT_COOLDOWN";
        if(intent.TargetId is not null)return "TRANSPORT_POINT_TARGET_REQUIRED";
        return AimFailure(w,ship,intent.AimPoint,intent.EndAimPoint);
    }
    static string? AimFailure(WorldState w,ShipState ship,Vec3? entrance,Vec3? exit){
        if(entrance is null||exit is null)return "TRANSPORT_TWO_POINTS_REQUIRED";
        try{_=w.TransportDoomsdayBindings[ship.Id].Plan(w.TimeUs,ship.Position,entrance,exit);}catch(EngineException e){return e.Code;}
        return null;
    }
    public static string? ActivationFailure(WorldState w,ShipState ship,AbilityState a){
        if(WarpEntry.Pending(w,ship.Id) is not null||w.ShipJumps.Any(j=>j.SourceId==ship.Id&&j.Status=="preparing"))return "TRANSPORT_SOURCE_TRAVEL_PENDING";
        if(w.TransportDoomsdayShots.Count>=10000)return "TRANSPORT_HISTORY_BUDGET";
        return AimFailure(w,ship,a.BeamAim,a.BeamEndAim);
    }
    public static TransportWarpRestriction? WarpRestriction(WorldState w,string id,long time,long before)=>w.TransportDoomsdayShots
        .Where(s=>s.Status=="completed"&&s.EndSequence<before&&s.EndedAtUs<=time)
        .SelectMany(s=>s.Receivers.Where(r=>r.EntityId==id&&r.WarpRestrictedUntilUs>time)
            .Select(r=>new TransportWarpRestriction(s.Id,s.SourceId,s.ModuleId,id,s.EndedAtUs!.Value,s.EndSequence!.Value,r.WarpRestrictedUntilUs!.Value)))
        .OrderByDescending(r=>r.ExpiresAtUs).ThenBy(r=>r.AppliedSequence).FirstOrDefault();
}
