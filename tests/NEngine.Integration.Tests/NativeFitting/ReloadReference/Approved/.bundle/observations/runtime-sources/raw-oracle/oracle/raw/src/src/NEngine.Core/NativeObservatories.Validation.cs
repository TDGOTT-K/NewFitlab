namespace NEngine.Core;
public static partial class NativeObservatories
{
    public static void Validate(WorldState w,WorldState initial){
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool b){if(!b)throw new EngineException("CHECKPOINT_OBSERVATORY","Observatory source, inventory, deployment or pulse history differs.");}
        Need(w.ObservatoryPulses is not null&&w.ObservatoryPulses.Count<=4096&&w.ObservatoryPulses.All(p=>p is not null&&p.Pulse is not null&&p.Attempts is not null));
        Need(w.ObservatoryDeployments is not null&&w.ObservatoryDeployments.Count<=32&&w.ObservatoryDeployments.All(d=>d is not null&&d.Intent is not null&&d.Position is not null)
            &&w.ObservatoryDeployments.Select(d=>d.EntityId).Distinct().Count()==w.ObservatoryDeployments.Count);
        if(w.ObservatoryPulses!.Count==0&&w.ObservatoryDeployments.Count==0&&w.Ships.All(s=>s.Observatory is null)&&initial.Ships.All(s=>s.Observatory is null))return;
        ValidateDefinitions(w);
        Need(w.Ships.All(s=>s.Cloaks is not null));
        long deploymentSequence=0,deploymentTime=0;
        foreach(var d in w.ObservatoryDeployments){
            Need(d.Sequence>deploymentSequence&&d.Sequence<=w.EventSequence&&d.TimeUs>=deploymentTime&&d.TimeUs<=w.TimeUs&&w.Ships.Any(s=>s.Id==d.EntityId&&s.Observatory is not null));
            deploymentSequence=d.Sequence;deploymentTime=d.TimeUs;WorldFactory.CheckVector(d.Position);
        }
        foreach(var ship in w.Ships){
            var original=initial.Ships.Single(s=>s.Id==ship.Id).Observatory;var r=ship.Observatory;
            Need((original is null)==(r is null));if(r is null)continue;
            Need(Wire.Hash(r.Plan)==Wire.Hash(original!.Plan)&&ship.Velocity==Vec3.Zero&&ship.CommandedVelocity==Vec3.Zero&&ship.SpatialPresence=="local"&&ship.Abilities.Count==0&&ship.Locks.Count==0&&ship.Navigation is null);
            var deployed=w.ObservatoryDeployments.SingleOrDefault(d=>d.EntityId==ship.Id);
            if(r.Life is null){Need(deployed is null&&r.Status=="inventory"&&r.DeploymentIntent is null&&r.DeploymentSequence is null&&r.DeploymentPosition is null&&r.EndSequence is null&&!ship.Destroyed);continue;}
            Observatories.Validate(r.Plan.Input.Settings,r.Life,w.TimeUs);
            Need(r.Life.Id==ship.Id&&r.Life.ProcessedUntilUs==w.TimeUs&&r.Status==Observatories.Status(r.Plan.Input.Settings,r.Life,w.TimeUs)&&r.DeploymentSequence is >0&&r.DeploymentSequence<=w.EventSequence
                &&r.DeploymentPosition is not null&&r.DeploymentPosition==ship.Position&&r.DeploymentIntent is not null);
            var cmd=r.DeploymentIntent!;var owner=w.Ships.Single(s=>s.Id==r.Plan.OwnerId);
            Need(deployed is not null&&deployed.Sequence==r.DeploymentSequence&&deployed.TimeUs==r.Life.DeployedAtUs&&deployed.Position==r.DeploymentPosition&&Wire.Hash(deployed.Intent)==Wire.Hash(cmd));
            Need(cmd.Kind=="DeployObservatory"&&cmd.EntityId==owner.Id&&cmd.TargetId==ship.Id&&w.Commands.GetValueOrDefault(CommandIdentity.Key(owner.Team,cmd.CommandId))==Wire.Hash(cmd));
            var atDeployment=w with{Ships=w.Ships.Select(s=>s.Observatory is {} other?s with{Destroyed=false,Observatory=other with{Status=other.DeploymentSequence<r.DeploymentSequence&&other.Life is {} life
                &&life.DeployedAtUs<=r.Life.DeployedAtUs&&life.DeployedAtUs+other.Plan.Input.Settings.LifetimeUs>r.Life.DeployedAtUs
                &&(life.DestroyedAtUs is null||life.DestroyedAtUs>r.Life.DeployedAtUs)?"active":"inventory"}}:s).ToList()};
            Need(Admission(atDeployment,owner with{Position=r.DeploymentPosition!},ship with{Observatory=r with{Status="inventory"}}) is null);
            Need(ship.Destroyed==(r.Status=="destroyed"));
            Need(r.Status is "destroyed" or "expired"?r.EndSequence>r.DeploymentSequence&&r.EndSequence<=w.EventSequence:r.EndSequence is null);
            var records=w.ObservatoryPulses.Where(p=>p.Pulse.ObservatoryId==ship.Id).ToArray();Need(records.Length==r.Life.PulsesIssued);
            Need(records.Select(p=>p.Pulse.Ordinal).SequenceEqual(Enumerable.Range(1,r.Life.PulsesIssued)));
        }
        long sequence=0,time=0;
        foreach(var p in w.ObservatoryPulses){
            Need(p is not null&&p.Pulse is not null&&p.Attempts is not null);Need(p!.Sequence>sequence&&p.Sequence<=w.EventSequence&&p.Pulse.TimeUs>=time&&p.Pulse.TimeUs<=w.TimeUs);
            sequence=p.Sequence;time=p.Pulse.TimeUs;
            var source=w.Ships.SingleOrDefault(s=>s.Id==p.Pulse.ObservatoryId)?.Observatory;Need(source?.Life is not null);
            var settings=source!.Plan.Input.Settings;var life=source.Life!;
            Need(p.Sequence>source.DeploymentSequence&&p.Pulse.Ordinal>0&&p.Pulse.Chance==settings.DecloakChance&&p.Pulse.TimeUs==life.DeployedAtUs+settings.ActivationDelayUs+(p.Pulse.Ordinal-1L)*settings.PulseIntervalUs
                &&p.Pulse.TimeUs<life.DeployedAtUs+settings.LifetimeUs&&(life.DestroyedAtUs is null||p.Pulse.TimeUs<life.DestroyedAtUs));
            var expected=w.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal).Select(s=>NativeCloaking.Historical(w,s,p.Sequence)).SelectMany(s=>s.Cloaks.Where(c=>c.Value.State.Cloaked).OrderBy(c=>c.Key,StringComparer.Ordinal).Select(c=>(s.Id,Module:c.Key,Cloak:c.Value))).ToArray();
            Need(p.Attempts.Count==expected.Length);
            for(var i=0;i<expected.Length;i++){
                var a=p.Attempts[i];var target=expected[i];Need(a is not null&&a.ShipId==target.Id&&a.ModuleId==target.Module&&a.Before==target.Cloak.State);
                var sample=Sample(w.Seed,p.Pulse.ObservatoryId,p.Pulse.Ordinal,a!.ShipId,a.ModuleId);var outcome=Observatories.ApplyPulse(p.Pulse,target.Cloak.Settings,a.Before,sample);
                Need(a.Sample==sample&&a.After==outcome.State&&a.Cause==outcome.Cause);
                if(outcome.Changed){var next=w.ObservatoryPulses.Where(r=>r.Sequence>p.Sequence).Select(r=>r.Sequence).DefaultIfEmpty(w.EventSequence+1).Min();
                    Need(w.CloakHistory.Count(r=>r.Sequence>p.Sequence&&r.Sequence<next&&r.TimeUs==p.Pulse.TimeUs&&r.ShipId==a.ShipId&&r.ModuleId==a.ModuleId&&r.Before==a.Before&&r.After==a.After&&r.Cause=="decloaking_pulse"&&r.Intent is null&&r.Contact is null)==1);}
            }
        }
    }
}
