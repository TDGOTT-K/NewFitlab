using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record ScriptPulsedGeometry(string Rule,string RangePolicy,double RangeMeters,ScriptNumber CylinderRadiusMeters,
    ScriptNumber NativeConeHalfAngleDegrees,ScriptNumber ExperimentalConeHalfAngleDegrees);
public sealed record ScriptPulsedParameters(double SourceDamageSignatureMeters,long WarningDurationUs,long DamageDurationUs,
    long PulseIntervalUs,long SourceCycleUs,long SourceReactivationDelayUs,double SourceEnergyRadiusMeters,double SourceEnergyAmountGJ,
    double SourceEnergySignatureMeters,ScriptNumber NativeFirstDamageOffsetUs,ScriptNumber NativePulseCount,
    long ExperimentalFirstDamageOffsetUs,long ExperimentalPulseCount);
public sealed record ScriptPulsedShot(ScriptBeamShot Lifecycle,ScriptPulsedGeometry Geometry);
public sealed record ScriptPulsedCapability(string Mechanism,ScriptSupport Support,string ReasonCode,string? Policy);
public sealed record ScriptPulsedDoomsday(ScriptSupport Support,string ReasonCode,string? ModuleId,string? Family,string? Policy,
    bool NativeRulesVerified,bool CheckpointRecoverySupported,ScriptPulsedParameters? Parameters,ScriptPulsedGeometry? Geometry,
    int? FuelTypeId,long? AvailableFuelUnits,ScriptNumber FuelUnitsPerActivation,bool? Immobile,bool? DepartureAndCloakBlocked,
    long? ImmobileUntilUs,long? RestrictedUntilUs,int RetentionLimit,int OmittedShots,IReadOnlyList<ScriptPulsedShot> Shots)
{
    public IReadOnlyList<ScriptPulsedCapability> Capabilities {get;init;}=[];
}

/// <summary>One stable own-team view across pulsed source families, preserving explicit shape applicability.</summary>
public static class ScriptPulsedDoomsdayViews
{
    static ScriptNumber NotApplicable(string reason)=>new(ScriptValueState.notApplicable,null,reason);
    public static ScriptPulsedDoomsday Missing()=>new(ScriptSupport.unsupported,"PULSED_DOOMSDAY_NOT_REGISTERED",null,null,null,
        false,false,null,null,null,null,NotApplicable("PULSED_DOOMSDAY_NOT_REGISTERED"),null,null,null,null,64,0,[]);
    static ScriptPulsedGeometry Geometry(string family,double range,double? radius,double? angle){
        if(family=="cone")return new(ConeGeometry.RuleVersion,"radial_spherical_cap",range,NotApplicable("CYLINDER_RADIUS_NOT_APPLICABLE"),
            new(ScriptValueState.unknown,null,"CONE_ANGLE_NOT_SOURCED"),ScriptNumber.Read(angle,"CONE_EXPERIMENT_ANGLE_UNAVAILABLE"));
        return new(BeamGeometry.RuleVersion,"axial_flat_caps",range,ScriptNumber.Read(radius,"BEAM_RADIUS_UNAVAILABLE"),
            NotApplicable("CONE_ANGLE_NOT_APPLICABLE"),NotApplicable("CONE_ANGLE_NOT_APPLICABLE"));
    }
    public static ScriptPulsedDoomsday Describe(string shipId,Observation observation){
        var v=observation.BeamDoomsdays.SingleOrDefault(d=>d.ShipId==shipId);if(v is null)return Missing();
        IPulsedDoomsdayParameters p=(IPulsedDoomsdayParameters?)v.Parameters??(IPulsedDoomsdayParameters?)v.ConeParameters??v.DisruptiveParameters
            ??throw new EngineException("PULSED_VIEW","Typed pulsed source parameters required.");
        var parameters=new ScriptPulsedParameters(p.DamageSignatureRadiusMeters,p.WarningDurationUs,p.DamageDurationUs,p.DamageCycleTimeUs,
            p.CycleUs,p.ReactivationDelayUs,p.EnergyNeutralizationRadiusMeters,p.EnergyNeutralizationAmountGJ,p.EnergyNeutralizationSignatureRadiusMeters,
            new(ScriptValueState.unknown,null,"PULSED_NATIVE_FIRST_PULSE_UNVERIFIED"),new(ScriptValueState.unknown,null,"PULSED_NATIVE_PULSE_COUNT_UNVERIFIED"),
            p.WarningDurationUs,PeriodicPulseSchedule.CountThrough(0,p.DamageCycleTimeUs,p.DamageDurationUs,p.DamageDurationUs-1));
        return new(ScriptSupport.supported,"REGISTERED_PULSED_EXPERIMENT_NOT_READINESS_OR_NATIVE_CERTIFICATION",v.ModuleId,v.Family,v.Policy,
            false,v.CheckpointRecoverySupported,parameters,Geometry(v.Family,p.SourceRangeMeters,v.Parameters?.DamageRadiusMeters??v.DisruptiveParameters?.DamageRadiusMeters,v.ExperimentalHalfAngleDegrees),
            p.FuelTypeId,v.Fuel.GetValueOrDefault(p.FuelTypeId),ScriptNumber.Known(p.FuelQuantity),observation.TimeUs<v.ImmobileUntilUs,
            observation.TimeUs<v.RestrictedUntilUs,v.ImmobileUntilUs,v.RestrictedUntilUs,64,v.OmittedShots,
            v.RecentShots.Select(s=>new ScriptPulsedShot(ScriptBeamDoomsdayViews.Shot(s),
                Geometry(s.Plan.Family,s.Plan.Geometry.LengthMeters,s.Plan.Geometry.RadiusMeters,s.Plan.Geometry.ExperimentalHalfAngleDegrees))).ToArray())
            {Capabilities=Capabilities(v)};
    }
    static IReadOnlyList<ScriptPulsedCapability> Capabilities(BeamDoomsdayView v){
        var result=new List<ScriptPulsedCapability>{
            new("pulseDamage",ScriptSupport.supported,"EXPLICIT_EXPERIMENT_NOT_NATIVE_CERTIFICATION",v.Policy),
            new("activationEnergyNeutralization",ScriptSupport.supported,"EXPLICIT_EXPERIMENT_NOT_NATIVE_CERTIFICATION",v.Policy)};
        if(v.DisruptiveParameters is null)return result.ToArray();
        result.Add(new("activeSiegePrerequisite",ScriptSupport.supported,"CHECKED_AT_SUBMISSION_AND_PAYMENT",v.Policy));
        result.Add(new("recipientRemoteAssistanceImpedance",v.ReceiverPolicy is null?ScriptSupport.unsupported:ScriptSupport.supported,
            v.ReceiverPolicy is null?"RECEIVER_EXPERIMENT_NOT_ENABLED":"HISTORICAL_UNIFIED_2116_EXPERIMENT_NOT_NATIVE_CERTIFICATION",v.ReceiverPolicy));
        result.Add(new("recipientWarpEntryRestriction",v.ReceiverWarpPolicy is null?ScriptSupport.unsupported:ScriptSupport.supported,
            v.ReceiverWarpPolicy is null?"RECEIVER_WARP_EXPERIMENT_NOT_ENABLED":"HARD_ENTRY_WAIT_NOT_SCRAMBLE_STRENGTH",v.ReceiverWarpPolicy));
        foreach(var mechanism in new[]{"recipientJumpDriveRestriction","recipientStargateRestriction","recipientDockingRestriction","recipientTetherRestriction"})
            result.Add(new(mechanism,ScriptSupport.unsupported,"REAL_ENTRY_NOT_IMPLEMENTED",null));
        foreach(var mechanism in new[]{"recipientMicroJumpRestriction","recipientCloakingRestriction"})
            result.Add(new(mechanism,ScriptSupport.unknown,"NATIVE_RECEIVER_RULE_UNVERIFIED_NOT_APPLIED",null));
        return result.ToArray();
    }
}
