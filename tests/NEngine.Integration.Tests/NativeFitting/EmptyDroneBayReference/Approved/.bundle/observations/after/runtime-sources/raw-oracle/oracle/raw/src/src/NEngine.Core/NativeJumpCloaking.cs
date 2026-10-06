namespace NEngine.Core;

/// <summary>Completed jump at experiment start; not a normal warp arrival or player-granted immunity.</summary>
public sealed record JumpArrival(string TransitId,string Origin)
{
    public string RuleVersion { get; init; }=NativeJumpCloaking.RuleVersion;
}
public sealed record JumpCloakRecord(long Sequence,long TimeUs,string ShipId,Intent? Intent,JumpCloakingState Before,JumpCloakingState After);
public static class NativeJumpCloaking
{
    public const string RuleVersion="completed-jump-at-experiment-start-v1";
    public static bool Protected(ShipState ship,long now)=>ship.JumpCloak is {} s&&JumpCloaking.Protected(s,now);
    public static void Initialize(Scenario scenario,ShipDefinition definition,ShipState ship){
        if(definition.JumpArrival is not {} arrival)return;
        if(arrival.RuleVersion!=RuleVersion||definition.Velocity!=Vec3.Zero||ship.Drone is not null||ship.Fighter is not null
            ||scenario.Ships.Count(s=>s.JumpArrival?.TransitId==arrival.TransitId)!=1
            ||scenario.SpatialTrips.Any(t=>t.ShipId==ship.Id))
            throw new EngineException("JUMP_ARRIVAL","Completed initial jump requires a stationary ship and command-driven subsequent travel.");
        ship.JumpCloak=JumpCloaking.Begin(arrival.TransitId,arrival.Origin,0);
    }
    public static JumpCloakingAction? Action(Intent intent)=>intent.Kind switch{
        "SetVelocity" or "Navigate"=>JumpCloakingAction.Move,"RequestWarp"=>JumpCloakingAction.Warp,_=>null};
    public static void Validate(WorldState world,WorldState initial){
        void Need(bool b){if(!b)throw new EngineException("CHECKPOINT_JUMP_CLOAK","Initial jump receipt, transitions and current protection must agree.");}
        Need(world.JumpCloakHistory is not null&&world.JumpCloakHistory.Count<=10000);
        if(world.JumpCloakHistory!.Count==0&&initial.Ships.All(s=>s.JumpCloak is null)&&world.Ships.All(s=>s.JumpCloak is null))return;
        var expected=initial.Ships.ToDictionary(s=>s.Id,s=>s.JumpCloak);long sequence=0,time=0;
        foreach(var r in world.JumpCloakHistory!){
            Need(r is not null);Need(r!.Sequence>sequence&&r.Sequence<=world.EventSequence&&r.TimeUs>=time&&r.TimeUs<=world.TimeUs);
            sequence=r.Sequence;time=r.TimeUs;Need(expected.TryGetValue(r.ShipId,out var prior)&&prior is not null&&prior==r.Before);
            JumpCloakingTransition change;
            if(r.Intent is {} intent){
                var ship=world.Ships.Single(s=>s.Id==r.ShipId);
                Need(intent.EntityId==ship.Id&&Action(intent) is not null&&world.Commands.GetValueOrDefault(CommandIdentity.Key(ship.Team,intent.CommandId))==Wire.Hash(intent));
                change=JumpCloaking.Apply(prior!,r.TimeUs,Action(intent)!.Value);
            }else change=JumpCloaking.Advance(prior!,r.TimeUs);
            Need(change.Changed&&change.Rejection is null&&change.State==r.After);expected[r.ShipId]=r.After;
        }
        foreach(var ship in world.Ships){
            Need(expected.TryGetValue(ship.Id,out var state)&&state==ship.JumpCloak);
            if(state is null)continue;
            JumpCloaking.Validate(state,world.TimeUs);Need(state.EndedAtUs is not null||world.TimeUs<state.ExpiresAtUs);
            if(Protected(ship,world.TimeUs))Need(ship.Velocity==Vec3.Zero&&ship.SpatialPresence=="local"&&!ship.Destroyed
                &&ship.Navigation is null&&ship.Locks.Count==0&&ship.Cloaks.Values.All(c=>!c.State.Cloaked)&&ship.Abilities.All(a=>!a.Active));
        }
    }
}
