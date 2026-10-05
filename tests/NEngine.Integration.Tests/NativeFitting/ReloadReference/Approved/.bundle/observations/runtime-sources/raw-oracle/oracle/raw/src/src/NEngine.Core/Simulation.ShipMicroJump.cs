namespace NEngine.Core;

public sealed partial class Simulation
{
    private void EmitShipJump(CombatEventKind kind,ShipMicroJumpPlan plan){
        Emit(kind,plan.SourceId,entity:"ship-jump-"+plan.ActivationSequence,amount:plan.Status=="completed"?(plan.After!-plan.Before!).Length():null,reason:plan.Reason,cause:plan.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Events[^1]=Events[^1] with{ShipJump=Wire.Clone(plan)};
        InterdictionEmitters.RecordJump(World,plan);
    }
    private bool ResolveShipJumps(){
        var changed=false;var displacedWarpField=false;var displacedShips=new HashSet<string>(StringComparer.Ordinal);
        for(var i=0;i<World.ShipJumps.Count;i++){
            var plan=World.ShipJumps[i];if(plan.Status!="preparing")continue;
            var ship=World.Ships.Single(s=>s.Id==plan.SourceId);var ability=ship.Abilities.Single(a=>a.Id==plan.AbilityId);
            var cause=ShipMicroJumpRuntime.CauseAt(World,plan,World.TimeUs,World.EventSequence+1);
            var reason=cause?.Reason;
            if(reason is null&&!ability.Active)throw new EngineException("SHIP_MJD_STOP_CAUSE_UNKNOWN","Inactive preparation has no supported termination cause; do not infer a manual command.");
            if(reason is null&&World.TimeUs<plan.DueAtUs)continue;
            ShipMicroJumpRuntime.UpdateFacing(ship);
            var prepared=plan with{StopIntent=null};
            var ended=reason is null?ShipMicroJump.Complete(prepared,World.TimeUs,ship.Position,ship.Facing!.Direction,ship.Velocity):
                ShipMicroJump.Cancel(prepared,World.TimeUs,reason,cause!.BlockerEffectId);
            if(ended.Status=="completed"){
                if(ended.Settings.Group is not null){
                    if(CapitalMicroJump.Field(ended.Settings))displacedWarpField=true;
                    var group=GroupMicroJump.Capture(World,ended);ended=ended with{GroupResult=group};
                    foreach(var receiver in group.Receivers.Where(r=>r.Moved&&r.EntityKind is "ship" or "drone" or "fighter")){
                        var passenger=World.Ships.Single(s=>s.Id==receiver.EntityId);
                        if(passenger.Drone?.Status!="returning"&&passenger.Fighter?.Status!="returning")ClearNavigation(passenger,"GROUP_MICROJUMP");
                        DiscreteDisplacements.Reanchor(passenger,receiver.After!,World.TimeUs);displacedShips.Add(passenger.Id);
                    }
                }
                ClearNavigation(ship,"SHIP_MICROJUMP");DiscreteDisplacements.Reanchor(ship,ended.After!,World.TimeUs);
                displacedShips.Add(ship.Id);
            }
            ended=ended with{EndSequence=World.EventSequence+1,CauseSequence=cause?.Sequence,StopIntent=reason=="MANUAL_STOP"?plan.StopIntent:null};
            foreach(var bomb in ended.GroupResult?.Receivers.Where(r=>r.Moved&&r.EntityKind=="bomb")??[])World.Bombs.Single(b=>b.Id==bomb.EntityId).Position=bomb.After!;
            foreach(var probe in ended.GroupResult?.Receivers.Where(r=>r.Moved&&r.EntityKind=="probe")??[]){
                var at=World.ProbeEntities.FindIndex(p=>p.Life.Id==probe.EntityId);
                World.ProbeEntities[at]=World.ProbeEntities[at] with{Position=probe.After!};
            }
            foreach(var probe in ended.GroupResult?.Receivers.Where(r=>r.Moved&&r.EntityKind=="warpProbe")??[]){
                var at=World.WarpProbes.FindIndex(p=>p.Id==probe.EntityId);
                World.WarpProbes[at]=World.WarpProbes[at] with{Position=probe.After!};displacedWarpField=true;
            }
            foreach(var probe in ended.GroupResult?.Receivers.Where(r=>r.Moved&&r.EntityKind=="stasisProbe")??[]){
                var at=World.StasisProbes.FindIndex(p=>p.Id==probe.EntityId);
                World.StasisProbes[at]=World.StasisProbes[at] with{Position=probe.After!};
            }
            World.ShipJumps[i]=ended;ability.Active=false;ability.Retry=null;
            ability.ReactivationReadyAtUs=ended.ReactivationReadyAtUs!.Value;ability.ReadyAtUs=ability.ReactivationReadyAtUs;
            EmitShipJump(ended.Status=="completed"?CombatEventKind.ShipJumpCompleted:ended.Status=="cancelled"?CombatEventKind.ShipJumpCancelled:CombatEventKind.ShipJumpFailed,ended);changed=true;
        }
        if(changed){
            ReconcileEffectsAndLocks();
            // Return guidance samples the settled source and owner positions after all serial jumps.
            if(World.TimeUs%NavigationSystem.SampleIntervalUs==0){
                var returning=World.Ships.Where(s=>(s.Drone?.Status=="returning"||s.Fighter?.Status=="returning")
                    &&s.Navigation is {Status:"active"} nav&&(displacedShips.Contains(s.Id)||displacedShips.Contains(nav.Request.TargetId))).ToArray();
                foreach(var passenger in returning)passenger.Navigation=passenger.Navigation! with{Sample=null};
                if(returning.Length>0){UpdateNavigation();ReconcileEffectsAndLocks();}
            }
        }
        return displacedWarpField;
    }
}
