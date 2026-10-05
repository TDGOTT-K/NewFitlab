namespace NEngine.Core;

public sealed partial class Simulation
{
    private void AttachBreacher(MissileState projectile)
    {
        var p=projectile.Breacher!;
        var attachment=new BreacherAttachment("attached-"+projectile.Id,projectile.Id,projectile.SourceId,projectile.AbilityId,projectile.TargetId,
            projectile.ActivationId,World.TimeUs,World.EventSequence+1,checked(World.TimeUs+p.DurationUs),p);
        var wasActive=World.BreacherAttachments.Any(a=>a.TargetId==attachment.TargetId&&a.Status=="active"&&a.ExpiresAtUs>World.TimeUs);
        World.BreacherAttachments.Add(attachment);
        if(!World.BreacherClocks.TryGetValue(attachment.TargetId,out var clock))World.BreacherClocks.Add(attachment.TargetId,clock=new(attachment.TargetId));
        if(!wasActive)clock.NextTickAtUs=World.TimeUs;
        Emit(CombatEventKind.BreacherAttached,attachment.SourceId,attachment.TargetId,attachment.Id,cause:attachment.ActivationId,reason:NativeBreacherPod.Policy);
        Events[^1]=Events[^1] with{BreacherAttachment=Wire.Clone(attachment)};
    }
    private void EndBreacher(BreacherAttachment a,string reason)
    {
        a.Status="ended";a.EndedAtUs=World.TimeUs;a.EndSequence=World.EventSequence+1;a.EndReason=reason;
        Emit(CombatEventKind.BreacherEnded,a.SourceId,a.TargetId,a.Id,cause:a.ActivationId,reason:reason);
        Events[^1]=Events[^1] with{BreacherAttachment=Wire.Clone(a)};
    }
    private void ResolveBreacherDamage()
    {
        foreach(var a in World.BreacherAttachments.Where(a=>a.Status=="active").OrderBy(a=>a.AttachmentSequence).ToArray()){
            var target=World.Ships.Single(s=>s.Id==a.TargetId);
            if(target.Destroyed)EndBreacher(a,"TARGET_DESTROYED");
            else if(a.ExpiresAtUs<=World.TimeUs)EndBreacher(a,"EXPIRED");
        }
        foreach(var (id,clock) in World.BreacherClocks.OrderBy(p=>p.Key,StringComparer.Ordinal)){
            var active=World.BreacherAttachments.Where(a=>a.TargetId==id&&a.Status=="active").OrderBy(a=>a.AttachmentSequence).ToArray();
            if(active.Length==0||clock.NextTickAtUs>World.TimeUs)continue;
            if(clock.NextTickAtUs!=World.TimeUs)throw new EngineException("BREACHER_CLOCK","HP-only tick boundary was skipped.");
            var target=World.Ships.Single(s=>s.Id==id);ResourceSystem.Materialize(target,World.TimeUs);
            var defense=target.Defense??throw new EngineException("BREACHER_NATIVE_TARGET_REQUIRED","Layered native target required.");
            var candidates=active.Select(a=>new BreacherCandidate(a.Id,BreacherDamage.BaseDamage(defense,a.Parameters))).ToArray();
            var winner=candidates.OrderByDescending(c=>c.RequestedHitpoints).First();
            var attachment=active.Single(a=>a.Id==winner.AttachmentId);
            var traces=NativeMotionGraph.Query(World,target,World.Effects.Where(e=>e.TargetId==id&&e.Status=="active").ToArray(),
                World.Effects.Where(e=>e.TargetId==id&&e.Status=="active").ToDictionary(e=>e.Id,e=>RangedEffects.Sample(World,e)),[6255])!;
            var receiver=traces["ship/6255"];var result=BreacherDamage.Apply(defense,winner.RequestedHitpoints,receiver.Value);
            var previousShield=defense.Layers[0].Hitpoints;target.Defense=result.Defense;target.Hitpoints=result.Defense.TotalHitpoints;
            ResourceSystem.ShieldChanged(target,previousShield,World.TimeUs);
            var tick=new BreacherTick(World.TimeUs,World.EventSequence+1,id,attachment.Id,attachment.SourceId,attachment.AbilityId,attachment.ActivationId,
                defense.Layers.Select(l=>l.Capacity).ToArray(),candidates,receiver,result);
            World.BreacherTicks.Add(tick);clock.TicksIssued++;clock.NextTickAtUs=checked(World.TimeUs+NativeBreacherPod.TickIntervalUs);
            Emit(CombatEventKind.BreacherTickResolved,attachment.SourceId,id,attachment.Id,result.AppliedHitpoints,cause:attachment.ActivationId,reason:NativeBreacherPod.Policy);
            Events[^1]=Events[^1] with{BreacherTick=tick};
        }
    }
}
