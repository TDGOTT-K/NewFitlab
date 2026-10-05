namespace NEngine.Core;

public sealed record ScriptBeamParameters(double SourceRangeMeters,double SourceRadiusMeters,double SourceDamageSignatureMeters,
    long WarningDurationUs,long DamageDurationUs,long PulseIntervalUs,long SourceCycleUs,long SourceReactivationDelayUs,
    double SourceEnergyRadiusMeters,double SourceEnergyAmountGJ,double SourceEnergySignatureMeters,
    ScriptNumber NativeFirstDamageOffsetUs,ScriptNumber NativePulseCount,long ExperimentalFirstDamageOffsetUs,long ExperimentalPulseCount);
public sealed record ScriptBeamShot(string Id,string ModuleId,string? CommandId,string Status,long ActivationEventSequence,
    long StartedAtUs,long FirstPulseAtUs,long EndExclusiveUs,long? NextPulseAtUs,long PulsesIssued,long PulseCount,
    Vec3 OriginMeters,Vec3 AimPointMeters,Vec3? EndAimPointMeters,double SampledDamagePerPulseHP,
    long ImmobileUntilUs,long RestrictedUntilUs,long? EndedAtUs,long? EndEventSequence,string? ReasonCode,
    double PaidCapacitorGJ,int? FuelTypeId,long PaidFuelUnits)
{
    public ScriptNumber AttributedHitpointLossHP {get;init;}=new(ScriptValueState.unknown,null,"PER_ACTIVATION_HITPOINT_ATTRIBUTION_UNSUPPORTED");
}
public sealed record ScriptBeamDoomsday(ScriptSupport Support,string ReasonCode,string? ModuleId,string? Family,string? Policy,
    string? GeometryRule,bool NativeRulesVerified,bool CheckpointRecoverySupported,ScriptBeamParameters? Parameters,
    int? FuelTypeId,long? AvailableFuelUnits,ScriptNumber FuelUnitsPerActivation,
    bool? Immobile,bool? DepartureAndCloakBlocked,long? ImmobileUntilUs,long? RestrictedUntilUs,
    int RetentionLimit,int OmittedShots,IReadOnlyList<ScriptBeamShot> Shots);

/// <summary>Registered own-team experiment; no source graph, operator transcript or unseen receiver list.</summary>
public static class ScriptBeamDoomsdayViews
{
    internal static ScriptBeamShot Shot(BeamDoomsdayShot s)=>new ScriptBeamShot(s.Id,s.ModuleId,s.Origin.CommandId,s.Status,s.ActivationSequence,s.Plan.StartedAtUs,
                s.Plan.FirstAtUs,s.Plan.EndExclusiveUs,s.Status=="pending"?PeriodicPulseSchedule.Next(s.Plan.FirstAtUs,s.Plan.IntervalUs,s.Plan.EndExclusiveUs,s.PulsesIssued):null,
                s.PulsesIssued,s.Plan.PulseCount,s.Plan.Geometry.Origin with{},s.Plan.Geometry.AimPoint with{},s.Plan.Geometry.EndAimPoint is {} end?end with{}:null,
                s.Damage,s.ImmobileUntilUs,s.RestrictedUntilUs,s.EndedAtUs,s.EndSequence,s.Reason,s.Payment.CapacitorBefore-s.Payment.CapacitorAfter,s.Payment.FuelTypeId,s.Payment.ChargedFuelUnits);
    public static ScriptBeamDoomsday Missing()=>new(ScriptSupport.unsupported,"BEAM_NOT_REGISTERED",null,null,null,null,false,false,null,null,null,
        new(ScriptValueState.notApplicable,null,"BEAM_NOT_REGISTERED"),null,null,null,null,64,0,[]);
    public static ScriptBeamDoomsday Describe(string shipId,Observation observation){
        var v=observation.BeamDoomsdays.SingleOrDefault(d=>d.ShipId==shipId);if(v is null)return Missing();
        if(v.DisruptiveParameters is not null)return Missing() with{ReasonCode="DISRUPTIVE_RECEIVER_EFFECTS_DEVELOPMENT",ModuleId=v.ModuleId,Family=v.Family,Policy=v.Policy,CheckpointRecoverySupported=v.CheckpointRecoverySupported,FuelUnitsPerActivation=new(ScriptValueState.unknown,null,"DISRUPTIVE_RECEIVER_EFFECTS_DEVELOPMENT")};
        if(v.ConeParameters is not null)return Missing() with{ReasonCode="PULSED_DOOMSDAY_VIEW_REQUIRED",ModuleId=v.ModuleId,Family=v.Family,Policy=v.Policy,GeometryRule=ConeGeometry.RuleVersion,CheckpointRecoverySupported=v.CheckpointRecoverySupported,FuelUnitsPerActivation=new(ScriptValueState.unknown,null,"PULSED_DOOMSDAY_VIEW_REQUIRED")};
        var p=v.Parameters??throw new EngineException("BEAM_VIEW","Beam parameters required.");
        var parameters=new ScriptBeamParameters(p.SourceRangeMeters,p.DamageRadiusMeters,p.DamageSignatureRadiusMeters,
            p.WarningDurationUs,p.DamageDurationUs,p.DamageCycleTimeUs,p.CycleUs,p.ReactivationDelayUs,
            p.EnergyNeutralizationRadiusMeters,p.EnergyNeutralizationAmountGJ,p.EnergyNeutralizationSignatureRadiusMeters,
            new(ScriptValueState.unknown,null,"BEAM_NATIVE_FIRST_PULSE_UNVERIFIED"),new(ScriptValueState.unknown,null,"BEAM_NATIVE_PULSE_COUNT_UNVERIFIED"),
            p.WarningDurationUs,PeriodicPulseSchedule.CountThrough(0,p.DamageCycleTimeUs,p.DamageDurationUs,p.DamageDurationUs-1));
        return new(ScriptSupport.supported,"REGISTERED_BEAM_EXPERIMENT_NOT_READINESS_OR_NATIVE_CERTIFICATION",v.ModuleId,v.Family,v.Policy,
            BeamGeometry.RuleVersion,false,v.CheckpointRecoverySupported,parameters,p.FuelTypeId,v.Fuel.GetValueOrDefault(p.FuelTypeId),ScriptNumber.Known(p.FuelQuantity),
            observation.TimeUs<v.ImmobileUntilUs,observation.TimeUs<v.RestrictedUntilUs,v.ImmobileUntilUs,v.RestrictedUntilUs,64,v.OmittedShots,
            v.RecentShots.Select(Shot).ToArray());
    }
}
