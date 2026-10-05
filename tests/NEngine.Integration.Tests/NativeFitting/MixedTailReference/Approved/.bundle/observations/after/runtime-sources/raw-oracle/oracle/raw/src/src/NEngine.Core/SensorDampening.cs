namespace NEngine.Core;

public sealed record SensorDampeningReceiver(bool Allowed,double StrengthMultiplier);
public static class SensorDampening
{
    public const string RuleVersion="sensor-dampening-receiver-v1";
    public static void Validate(SensorDampeningReceiver receiver){
        if(!double.IsFinite(receiver.StrengthMultiplier)||receiver.StrengthMultiplier is <0 or >1)
            throw new EngineException("SENSOR_DAMPENING_RECEIVER","Explicit sensor dampening multiplier in [0,1] required.");
    }
    public static string? Failure(ShipState target,EffectPayload payload)=>!payload.SensorDampening?null:
        target.SensorDampeningReceiver is null?"TARGET_SENSOR_DEFENSE_REQUIRED":!target.SensorDampeningReceiver.Allowed?"IMMUNE":null;
    public static double StrengthMultiplier(ShipState target,EffectPayload payload)=>(1-target.EffectResistances.GetValueOrDefault(payload.Channel))
        *(payload.SensorDampening?(target.SensorDampeningReceiver??throw new EngineException("TARGET_SENSOR_DEFENSE_REQUIRED","Missing sensor receiver.")).StrengthMultiplier:1);
}
