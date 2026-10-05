using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class RemoteTrackingBoosting
{
    public const string RuleVersion="paid-remote-tracking-assistance-v1";
    public static void ValidatePayload(EffectPayload p){
        if(!p.RemoteTrackingBoost)return;
        if(!EveRemoteTracking.Channels.Any(c=>c.Channel==p.Channel)||p.Percent is <0 or >1000||p.DurationMode!="fixed"
            ||p.Chance!=1||p.StackingGroup!="default"||!p.MaintainRange||p.FalloffMeters is null||p.LocalWeaponBoost||p.LocalSensorBoost
            ||p.RemoteSensorBoost||p.SensorDampening||p.Propulsion is not null||p.Ecm is not null||p.CommandBurst is not null
            ||p.IntrinsicSourceRestriction||p.FighterSupportControl||p.FighterInterception||p.FocusedInterdiction is not null
            ||p.Emitter is not null||p.BubbleImmunity is not null||p.Scrambler is not null||p.ModuleBlock is not null||p.WarpStrength is not null)
            throw new EngineException("REMOTE_TRACKING_PAYLOAD","Remote tracking requires dedicated nonnegative maintained gunnery assistance channels.");
    }
    public static bool Recipient(NativeMotionBinding native,string abilityId)=>native.Snapshot.Graph.Items
        .Any(i=>i.Id=="module."+abilityId&&i.Online&&i.CategoryId==7&&i.RequiredSkills.ContainsKey(3300));
    public static string? TargetFailure(WorldState world,ShipState target,EffectPayload p)=>!p.RemoteTrackingBoost?null:
        !world.FittingGraphs.TryGetValue(target.Id,out var native)?"TARGET_NATIVE_GUNNERY_REQUIRED":
        !target.Abilities.Any(a=>a.Turret is not null&&Recipient(native,a.Id))?"NO_COMPATIBLE_ABILITIES":null;
}
