namespace NEngine.Core;

public sealed record SensorBoostReceiver(bool EwAllowed,double StrengthMultiplier);
public static class SensorBoosting
{
    public const string RuleVersion="remote-sensor-boost-receiver-v1";
    static bool Assistance(EffectPayload p)=>p.RemoteSensorBoost||p.RemoteTrackingBoost;
    public static void Validate(SensorBoostReceiver receiver){if(!double.IsFinite(receiver.StrengthMultiplier)||receiver.StrengthMultiplier is <0 or >1)throw new EngineException("SENSOR_BOOST_RECEIVER","Explicit sensor assistance multiplier in [0,1] required.");}
    public static string? StaticFailure(ShipState target,EffectPayload p)=>!Assistance(p)?null:
        target.SensorBoostReceiver is null?"TARGET_SENSOR_BOOST_RECEIVER_REQUIRED":p.RemoteSensorBoost&&!target.SensorBoostReceiver.EwAllowed?"EW_IMMUNE_TARGET":
        !target.RemoteAssistance.Allowed?"ASSISTANCE_BLOCKED":null;
    public static string? Failure(WorldState world,ShipState target,EffectPayload p,string? sourceId=null)=>(Assistance(p)&&sourceId==target.Id?"REMOTE_TARGET_REQUIRED":null)??StaticFailure(target,p)
        ??(Assistance(p)&&world.Effects.Any(e=>e.TargetId==target.Id&&(e.Channel is EffectChannel.RemoteRepairInhibit or EffectChannel.InterdictionEmission)&&e.Status=="active")?"ASSISTANCE_BLOCKED":null);
    public static bool AppliedLegally(WorldState world,ShipState target,EffectPayload p,EffectState effect)=>StaticFailure(target,p) is null
        &&(!Assistance(p)||effect.SourceId!=target.Id&&!world.Effects.Any(e=>e.TargetId==target.Id&&(e.Channel is EffectChannel.RemoteRepairInhibit or EffectChannel.InterdictionEmission)&&e.StartEventSequence<effect.StartEventSequence&&(e.EndEventSequence is null||e.EndEventSequence>effect.StartEventSequence)));
    public static double Multiplier(ShipState target,EffectPayload p)=>Assistance(p)?(target.SensorBoostReceiver??throw new EngineException("TARGET_SENSOR_BOOST_RECEIVER_REQUIRED","Missing remote assistance receiver.")).StrengthMultiplier:1;
    public static void Reconcile(WorldState world){
        var blockers=world.Effects.Where(e=>e.Status=="active"&&(e.Channel is EffectChannel.RemoteRepairInhibit or EffectChannel.InterdictionEmission)).GroupBy(e=>e.TargetId).ToDictionary(g=>g.Key,g=>g.OrderBy(e=>e.Id,StringComparer.Ordinal).First());
        if(blockers.Count==0)return;
        foreach(var e in world.Effects.Where(e=>e.Status=="active"&&blockers.ContainsKey(e.TargetId))){
            var ability=world.Ships.FirstOrDefault(s=>s.Id==e.SourceId)?.Abilities.FirstOrDefault(a=>a.Id==e.AbilityId);
            var payload=ability?.Effects.SingleOrDefault(p=>p.RuleId==e.RuleId&&Assistance(p));
            if(payload is null)continue;
            EffectSystem.End(e,world.TimeUs,payload.RemoteTrackingBoost?"TRACKING_ASSISTANCE_BLOCKED":"SENSOR_ASSISTANCE_BLOCKED");e.EndCauseEffectId=blockers[e.TargetId].Id;
        }
    }
    public static bool ValidateEnding(WorldState world,EffectState e){
        if(e.EndReason is not ("SENSOR_ASSISTANCE_BLOCKED" or "TRACKING_ASSISTANCE_BLOCKED"))return false;
        var blocker=world.Effects.FirstOrDefault(b=>b.Id==e.EndCauseEffectId);
        var ability=world.Ships.Single(s=>s.Id==e.SourceId).Abilities.Single(a=>a.Id==e.AbilityId);
        var payload=ability.Effects.SingleOrDefault(p=>p.RuleId==e.RuleId&&Assistance(p));
        if(e.Status!="ended"||payload is null||e.EndReason!=(payload.RemoteTrackingBoost?"TRACKING_ASSISTANCE_BLOCKED":"SENSOR_ASSISTANCE_BLOCKED")||blocker?.Channel is not (EffectChannel.RemoteRepairInhibit or EffectChannel.InterdictionEmission)||blocker.TargetId!=e.TargetId
            ||e.EndedAtUs>=e.ExpiresAtUs||blocker.StartedAtUs>e.EndedAtUs||blocker.StartEventSequence>=e.EndEventSequence||blocker.EndEventSequence is long end&&end<=e.EndEventSequence)
            throw new EngineException("EFFECT_STATE","Interrupted sensor assistance lacks valid blocker history.");
        return true;
    }
}
