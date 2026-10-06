namespace NEngine.Core;

public sealed record ScriptTransportParameters(double SourceRangeMeters,double SourceSphereRadiusMeters,long WarningDurationUs,
    long SourceCycleUs,long SourceReactivationDelayUs,double SourceEnergyRadiusMeters,double SourceEnergyAmountGJ,double SourceEnergySignatureMeters,
    long SourceImmobilityDurationUs,long SourceDepartureAndCloakRestrictionDurationUs,ScriptNumber NativeTransportOffsetUs,
    long ExperimentalTransportOffsetUs,long ExperimentalCapitalWarpRestrictionDurationUs,string CapitalDurationSource,ScriptNumber SourceDisallowInEmpireSpace);
public sealed record ScriptTransportShot(string Id,string ModuleId,string? CommandId,string Status,long ActivationEventSequence,
    long StartedAtUs,long ResolveAtUs,Vec3 SourcePositionMeters,Vec3 EntranceMeters,Vec3 ExitMeters,
    long ImmobileUntilUs,long RestrictedUntilUs,long? EndedAtUs,long? EndEventSequence,string? ReasonCode,
    double PaidCapacitorGJ,int? FuelTypeId,long PaidFuelUnits)
{
    public ScriptNumber MovedEntityCount {get;init;}=new(ScriptValueState.unknown,null,"GLOBAL_RECEIVER_OUTCOMES_NOT_EXPOSED");
}
public sealed record ScriptTransportCapability(string Mechanism,ScriptSupport Support,string ReasonCode,string? Policy);
public sealed record ScriptTransportDoomsday(ScriptSupport Support,string ReasonCode,string? ModuleId,string? Policy,
    bool NativeRulesVerified,bool CheckpointRecoverySupported,ScriptTransportParameters? Parameters,
    int? FuelTypeId,long? AvailableFuelUnits,ScriptNumber FuelUnitsPerActivation,
    bool? Immobile,bool? DepartureAndCloakBlocked,long? ImmobileUntilUs,long? RestrictedUntilUs,
    int RetentionLimit,int OmittedShots,IReadOnlyList<ScriptTransportShot> Shots,IReadOnlyList<ScriptTransportCapability> Capabilities);
public sealed record ScriptTransportWarpGate(ScriptValueState State,bool? Blocked,long? ExpiresAtUs,string ReasonCode);
public sealed record TransportDoomsdayView(string EntityId,ScriptTransportDoomsday State);
public sealed record TransportWarpGateView(string EntityId,ScriptTransportWarpGate State);

/// <summary>Own-team source history and own received gate only; no foreign receiver roster or source identity disclosure.</summary>
public static class ScriptTransportDoomsdayViews
{
    public static ScriptTransportDoomsday Missing()=>new(ScriptSupport.unsupported,"TRANSPORT_NOT_REGISTERED",null,null,false,false,null,null,null,
        new(ScriptValueState.notApplicable,null,"TRANSPORT_NOT_REGISTERED"),null,null,null,null,64,0,[],[]);
    public static ScriptTransportWarpGate UnknownGate()=>new(ScriptValueState.unknown,null,null,"TRANSPORT_WARP_GATE_NOT_PROJECTED");
    public static IReadOnlyList<TransportDoomsdayView> Observe(WorldState w,string team)=>w.TransportDoomsdayBindings
        .Where(b=>w.Ships.Single(s=>s.Id==b.Key).Team==team).OrderBy(b=>b.Key,StringComparer.Ordinal).Select(b=>{
            var input=b.Value.Input;var p=input.Parameters;var policy=b.Value.Experiment.Policy;
            var shots=w.TransportDoomsdayShots.Where(s=>s.SourceId==b.Key).ToArray();
            var immobile=shots.Select(s=>(long?)s.ImmobileUntilUs).Max();var restricted=shots.Select(s=>(long?)s.RestrictedUntilUs).Max();
            var parameters=new ScriptTransportParameters(p.SourceRangeMeters,p.SourceSphereRadiusMeters,p.WarningDurationUs,p.CycleUs,p.ReactivationDelayUs,
                p.EnergyNeutralizationRadiusMeters,p.EnergyNeutralizationAmountGJ,p.EnergyNeutralizationSignatureRadiusMeters,p.ImmobilityDurationUs,p.NoJumpOrCloakDurationUs,
                input.NativeTransportOffsetUs with{},p.WarningDurationUs,input.DescribedCapitalWarpRestrictionDurationUs,input.CapitalRestrictionDurationSource,p.DisallowInEmpireSpace with{});
            var history=shots.TakeLast(64).Select(s=>new ScriptTransportShot(s.Id,s.ModuleId,s.Origin.CommandId,s.Status,s.ActivationSequence,s.Plan.StartedAtUs,
                s.Plan.ExperimentalResolveAtUs,s.Plan.Geometry.SourcePositionMeters with{},s.Plan.Geometry.EntranceMeters with{},s.Plan.Geometry.ExitMeters with{},
                s.ImmobileUntilUs,s.RestrictedUntilUs,s.EndedAtUs,s.EndSequence,s.Reason,s.Payment.CapacitorBefore-s.Payment.CapacitorAfter,s.Payment.FuelTypeId,s.Payment.ChargedFuelUnits){MovedEntityCount=s.Status=="cancelled"?ScriptNumber.Known(0):s.Status=="pending"?new(ScriptValueState.notApplicable,null,"TRANSPORT_NOT_RESOLVED"):new(ScriptValueState.unknown,null,"GLOBAL_RECEIVER_OUTCOMES_NOT_EXPOSED")}).ToArray();
            return new TransportDoomsdayView(b.Key,new(ScriptSupport.supported,"REGISTERED_TRANSPORT_EXPERIMENT_NOT_READINESS_OR_NATIVE_CERTIFICATION",input.ModuleId,policy,
                false,true,parameters,p.FuelTypeId,BattleFuelAccounts.Balance(w,b.Key,b.Value.Input.ModuleId,w.TransportDoomsdayFuel.GetValueOrDefault(b.Key)??[]).GetValueOrDefault(p.FuelTypeId),ScriptNumber.Known(p.FuelQuantity),w.TimeUs<immobile,w.TimeUs<restricted,
                immobile,restricted,64,Math.Max(0,shots.Length-64),history,Capabilities(policy)));
        }).ToArray();
    public static IReadOnlyList<TransportWarpGateView> ObserveGates(WorldState w,string team)=>w.Ships.Where(s=>s.Team==team).OrderBy(s=>s.Id,StringComparer.Ordinal)
        .Select(s=>{var gate=TransportDoomsdays.WarpRestriction(w,s.Id,w.TimeUs,w.EventSequence+1);return new TransportWarpGateView(s.Id,
            new(ScriptValueState.known,gate is not null,gate?.ExpiresAtUs,gate is null?"NO_ACTIVE_TRANSPORT_WARP_RESTRICTION":"TRANSPORT_RECEIVER_WARP_BLOCKED"));}).ToArray();
    public static ScriptTransportDoomsday Describe(string id,Observation o)=>o.TransportDoomsdays.SingleOrDefault(v=>v.EntityId==id)?.State??Missing();
    public static ScriptTransportWarpGate Gate(string id,Observation o)=>o.TransportWarpGates.SingleOrDefault(v=>v.EntityId==id)?.State??UnknownGate();
    static IReadOnlyList<ScriptTransportCapability> Capabilities(string policy){
        var rows=new List<ScriptTransportCapability>();
        foreach(var mechanism in new[]{"twoPointTransport","activationEnergyNeutralization","sourceImmobility","sourceDepartureAndCloakRestriction","capitalRecipientWarpEntryRestriction","checkpointRecovery"})
            rows.Add(new(mechanism,ScriptSupport.supported,"EXPLICIT_EXPERIMENT_NOT_NATIVE_CERTIFICATION",policy));
        foreach(var mechanism in new[]{"nonShipTransport","recipientJumpDriveRestriction","recipientStargateRestriction","recipientDockingRestriction","recipientTetherRestriction"})
            rows.Add(new(mechanism,ScriptSupport.unsupported,"REAL_ENTRY_OR_ENTITY_TRANSPORT_NOT_IMPLEMENTED",null));
        foreach(var mechanism in new[]{"nativeTransportTiming","nativeReceiverRules","nonCapitalResidualRestriction","cloakedRecipientRule","sourceSelfTransport"})
            rows.Add(new(mechanism,ScriptSupport.unknown,"NATIVE_RULE_UNVERIFIED_NOT_APPLIED",null));
        return rows.ToArray();
    }
}
