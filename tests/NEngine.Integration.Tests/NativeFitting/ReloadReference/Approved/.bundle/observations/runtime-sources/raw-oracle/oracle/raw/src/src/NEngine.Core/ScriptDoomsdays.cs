namespace NEngine.Core;

public sealed record ScriptDoomsdayShot(string Id,string ModuleId,string TargetId,string? CommandId,string Status,
    long ActivationEventSequence,long StartedAtUs,long DueAtUs,long ImmobileUntilUs,long RestrictedUntilUs,
    long? EndedAtUs,long? EndEventSequence,string? ReasonCode,double SampledDamageHP,ScriptNumber SubmittedDamageHP,
    double PaidCapacitorGJ,int? FuelTypeId,long PaidFuelUnits);
public sealed record ScriptDoomsday(ScriptSupport Support,string ReasonCode,string? ModuleId,string? Policy,
    ScriptNumber NativeRangeMeters,ScriptNumber ExperimentalRangeMeters,int? FuelTypeId,long? AvailableFuelUnits,
    ScriptNumber FuelUnitsPerActivation,long? DamageDelayUs,long? ImmobilityDurationUs,long? DepartureAndCloakRestrictionDurationUs,
    bool? Immobile,bool? DepartureAndCloakBlocked,long? ImmobileUntilUs,long? RestrictedUntilUs,
    int RetentionLimit,int OmittedShots,IReadOnlyList<ScriptDoomsdayShot> Shots);

/// <summary>Own-team registered experiment projection; never exposes source graphs or operator replay.</summary>
public static class ScriptDoomsdayViews
{
    public static ScriptDoomsday Missing()=>new(ScriptSupport.unsupported,"DOOMSDAY_NOT_REGISTERED",null,null,
        new(ScriptValueState.notApplicable,null,"DOOMSDAY_NOT_REGISTERED"),new(ScriptValueState.notApplicable,null,"DOOMSDAY_NOT_REGISTERED"),
        null,null,new(ScriptValueState.notApplicable,null,"DOOMSDAY_NOT_REGISTERED"),null,null,null,null,null,null,null,64,0,[]);
    public static ScriptDoomsday Describe(string shipId,Observation observation){
        var v=observation.Doomsdays.SingleOrDefault(d=>d.ShipId==shipId);if(v is null)return Missing();
        return new(ScriptSupport.supported,"EXPLICIT_DOOMSDAY_EXPERIMENT_NOT_ADMISSION",v.ModuleId,v.Policy,
            new(ScriptValueState.unknown,null,"DOOMSDAY_NATIVE_RANGE_UNVERIFIED"),ScriptNumber.Known(v.ExperimentalRangeMeters),
            v.FuelTypeId,v.Fuel.GetValueOrDefault(v.FuelTypeId),ScriptNumber.Known(v.FuelUnitsPerActivation),v.DamageDelayUs,
            v.ImmobilityDurationUs,v.DepartureAndCloakRestrictionDurationUs,v.Immobile,v.DepartureAndCloakBlocked,v.ImmobileUntilUs,v.RestrictedUntilUs,
            64,v.OmittedShots,v.RecentShots.Select(s=>new ScriptDoomsdayShot(s.Id,s.ModuleId,s.TargetId,s.Origin.CommandId,s.Status,
                s.ActivationSequence,s.StartedAtUs,s.DueAtUs,s.ImmobileUntilUs,s.RestrictedUntilUs,s.EndedAtUs,s.EndSequence,s.Reason,s.Damage,
                s.Status=="delivered"?ScriptNumber.Known(s.Damage):new(ScriptValueState.notApplicable,null,s.Status=="pending"?"DOOMSDAY_DAMAGE_PENDING":"DOOMSDAY_CANCELLED_NO_DAMAGE_SUBMITTED"),
                s.Payment.CapacitorBefore-s.Payment.CapacitorAfter,s.Payment.FuelTypeId,s.Payment.ChargedFuelUnits)).ToArray());
    }
}
