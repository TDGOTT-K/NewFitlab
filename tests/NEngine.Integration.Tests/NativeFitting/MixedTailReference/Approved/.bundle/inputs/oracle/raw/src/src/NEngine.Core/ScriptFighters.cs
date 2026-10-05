namespace NEngine.Core;

public sealed record ScriptFighterClassification(ScriptValueState State,string? SquadronClass,string? ReasonCode);
public sealed record ScriptFighter(ScriptValueState State,string? ReasonCode,string? OwnerEntityId,
    string? Status,long? ChangedAtUs,int? LivingMembers,int? TotalMembers)
{
    public ScriptFighterClassification Classification {get;init;}=new(ScriptValueState.unknown,null,"NOT_PROJECTED");
    public ScriptFighterService Service {get;init;}=ScriptFighterServices.Missing(ScriptSupport.unknown,"NOT_PROJECTED");
}
public sealed record ScriptSensorStrengths(ScriptNumber Radar,ScriptNumber Ladar,ScriptNumber Magnetometric,ScriptNumber Gravimetric);

/// <summary>Read-only projection of own-team observations; no world lookup or readiness inference.</summary>
public static class ScriptFighters
{
    public static ScriptFighter Describe(ShipState ship)=>ship.Fighter is {} fighter
        ?new(ScriptValueState.known,null,fighter.Settings.OwnerId,fighter.Status,fighter.ChangedAtUs,fighter.LivingMembers,fighter.Members.Count){
            Classification=fighter.Settings.SquadronClass is {} kind?new(ScriptValueState.known,kind,null):new(ScriptValueState.notApplicable,null,"UNCLASSIFIED_SQUADRON"),Service=ScriptFighterServices.Describe(ship)}
        :new(ScriptValueState.notApplicable,"NOT_FIGHTER_SQUADRON",null,null,null,null,null){Classification=new(ScriptValueState.notApplicable,null,"NOT_FIGHTER_SQUADRON"),Service=ScriptFighterServices.Describe(ship)};
    public static ScriptSensorStrengths Sensors(ShipState ship){
        var sensors=ship.Capabilities?.SensorStrengths;
        return new(ScriptNumber.Read(sensors?.Radar,"SENSOR_STRENGTH_UNAVAILABLE"),
            ScriptNumber.Read(sensors?.Ladar,"SENSOR_STRENGTH_UNAVAILABLE"),
            ScriptNumber.Read(sensors?.Magnetometric,"SENSOR_STRENGTH_UNAVAILABLE"),
            ScriptNumber.Read(sensors?.Gravimetric,"SENSOR_STRENGTH_UNAVAILABLE"));
    }
}
