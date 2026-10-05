namespace NEngine.Core;
public sealed partial class Simulation
{
    private string? DeployObservatory(ShipState owner,Intent intent){
        var item=World.Ships.SingleOrDefault(s=>s.Id==intent.TargetId&&s.Observatory is not null);
        if(item is null)return "OBSERVATORY_UNKNOWN";
        if(NativeObservatories.Admission(World,owner,item) is string failure)return failure;
        var r=item.Observatory!;item.Position=owner.Position;item.Velocity=Vec3.Zero;item.CommandedVelocity=Vec3.Zero;
        r.Status="deploying";r.Life=Observatories.Deploy(r.Plan.Input.Settings,item.Id,World.TimeUs);r.DeploymentPosition=item.Position;r.DeploymentIntent=Wire.Clone(intent);
        var e=Emit(CombatEventKind.ObservatoryDeployed,owner.Id,item.Id,reason:NativeObservatories.Policy,cause:intent.CommandId);r.DeploymentSequence=e.Sequence;
        var record=new ObservatoryDeploymentRecord(e.Sequence,World.TimeUs,item.Id,Wire.Clone(intent),item.Position);World.ObservatoryDeployments.Add(record);
        Events[^1]=e with{Observatory=Wire.Clone(r),ObservatoryDeployment=record};return null;
    }
    private void ExpireObservatories(){
        foreach(var item in World.Ships.Where(s=>s.Observatory is {Status:"deploying" or "active",Life:not null})){
            var r=item.Observatory!;if(World.TimeUs<r.Life!.DeployedAtUs+r.Plan.Input.Settings.LifetimeUs)continue;
            var update=Observatories.Advance(r.Plan.Input.Settings,r.Life,World.TimeUs);
            if(update.Pulses.Count!=0)throw new EngineException("OBSERVATORY_CLOCK","Earlier pulse boundary was skipped.");
            r.Life=update.State;r.Status="expired";var e=Emit(CombatEventKind.ObservatoryExpired,target:item.Id,reason:NativeObservatories.Policy);r.EndSequence=e.Sequence;Events[^1]=e with{Observatory=Wire.Clone(r)};
        }
    }
    private bool ResolveObservatories(){
        var changed=false;
        foreach(var item in World.Ships.Where(s=>s.Observatory?.Life is not null).OrderBy(s=>s.Id,StringComparer.Ordinal)){
            var r=item.Observatory!;var p=r.Plan.Input.Settings;
            if(item.Destroyed&&r.Life!.DestroyedAtUs is null){
                r.Life=Observatories.Destroy(p,r.Life,World.TimeUs);r.Status="destroyed";changed=true;
                var e=Emit(CombatEventKind.ObservatoryDestroyed,target:item.Id,reason:NativeObservatories.Policy);r.EndSequence=e.Sequence;Events[^1]=e with{Observatory=Wire.Clone(r)};
            }
            var update=Observatories.Advance(p,r.Life!,World.TimeUs);r.Life=update.State;
            var phase=Observatories.Status(p,r.Life,World.TimeUs);
            if(phase!=r.Status){changed=true;r.Status=phase;var e=Emit(phase=="active"?CombatEventKind.ObservatoryActivated:CombatEventKind.ObservatoryExpired,target:item.Id,reason:NativeObservatories.Policy);
                if(phase=="expired")r.EndSequence=e.Sequence;Events[^1]=e with{Observatory=Wire.Clone(r)};}
            foreach(var pulse in update.Pulses){
                changed=true;
                var attempts=new List<ObservatoryAttempt>();var e=Emit(CombatEventKind.ObservatoryPulse,item.Id,entity:item.Id,reason:NativeObservatories.Policy);var eventIndex=Events.Count-1;
                var record=new ObservatoryPulseRecord(e.Sequence,pulse,attempts);World.ObservatoryPulses.Add(record);
                // System-wide: no team, grid-distance or hostile visibility filter. Each target has its own key.
                foreach(var target in World.Ships.Where(s=>!s.Destroyed&&NativeCloaking.Hidden(s)).OrderBy(s=>s.Id,StringComparer.Ordinal))
                foreach(var (id,c) in target.Cloaks.Where(p=>p.Value.State.Cloaked).OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray()){
                    var sample=NativeObservatories.Sample(World.Seed,item.Id,pulse.Ordinal,target.Id,id);var result=Observatories.ApplyPulse(pulse,c.Settings,c.State,sample);
                    attempts.Add(new(target.Id,id,sample,c.State,result.State,result.Cause));
                    if(result.Changed)ChangeCloak(target,id,false,cause:"decloaking_pulse");
                }
                Events[eventIndex]=e with{ObservatoryPulse=Wire.Clone(record)};
            }
        }
        return changed;
    }
}
