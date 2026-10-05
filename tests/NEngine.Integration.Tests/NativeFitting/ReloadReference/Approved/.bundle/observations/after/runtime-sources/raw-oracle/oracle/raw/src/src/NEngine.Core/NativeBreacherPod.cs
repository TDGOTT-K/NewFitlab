using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record BreacherAttachment(string Id,string ProjectileId,string SourceId,string AbilityId,string TargetId,
    string ActivationId,long AttachedAtUs,long AttachmentSequence,long ExpiresAtUs,BreacherPodParameters Parameters)
{
    public string Status {get;set;}="active";
    public long? EndedAtUs {get;set;}
    public long? EndSequence {get;set;}
    public string? EndReason {get;set;}
}
public sealed record BreacherTargetClock(string TargetId)
{
    public long NextTickAtUs {get;set;}
    public long TicksIssued {get;set;}
}
public sealed record BreacherCandidate(string AttachmentId,double RequestedHitpoints);
public sealed record BreacherTick(long TimeUs,long Sequence,string TargetId,string AttachmentId,string SourceId,string AbilityId,
    string ActivationId,IReadOnlyList<double> Capacities,IReadOnlyList<BreacherCandidate> Candidates,DogmaTrace ReceiverTrace,BreacherDamageResult Damage);
public sealed record BreacherView(string Id,string TargetId,string? SourceId,string? AbilityId,long ExpiresAtUs,
    double DamageCapPerSecond,double HpPercentagePerSecond);

/// <summary>Native inputs with a declared one-second HP-only settlement clock, not server-tick certification.</summary>
public static class NativeBreacherPod
{
    public const string Policy="experimental-breacher-live-capacity-first-impact-second-clock-v1";
    public const long TickIntervalUs=1_000_000;
    public static void ValidateParameters(BreacherPodParameters p)
    {
        if(p is null||p.CycleUs is <1000 or >3_600_000_000||p.ReloadUs is <1000 or >3_600_000_000
            ||p.DurationUs is <=0 or >3_600_000_000||p.FlightLifetimeUs is <1000 or >3_600_000_000
            ||p.MagazineCapacity is <=0 or >100000||p.PodTypeId is not (85088 or 85089)
            ||new[]{p.CapacitorCostGJ,p.RangeMeters,p.SpeedMetersPerSecond,p.ProjectileHitpoints,p.SignatureRadiusMeters,p.DamageCapPerSecond,p.HpPercentagePerSecond,p.DetonationRangeMeters}.Any(x=>!double.IsFinite(x)||x<0||x>1e9)
            ||p.SpeedMetersPerSecond==0||p.ProjectileHitpoints==0||p.SignatureRadiusMeters==0||p.RangeMeters==0||p.DamageCapPerSecond==0||p.HpPercentagePerSecond is <=0 or >100)
            throw new EngineException("BREACHER_PARAMETERS","Bounded sourced physical pod and HP-only DoT parameters required.");
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship)
    {
        var abilities=ship.Abilities.Where(a=>a.Breacher is not null).ToArray();
        if(binding.BreacherPods is null||!binding.BreacherPods.Keys.Order(StringComparer.Ordinal).SequenceEqual(abilities.Select(a=>a.Id).Order(StringComparer.Ordinal))
            ||(abilities.Length==0?binding.BreacherPolicy is not null:binding.BreacherPolicy!=Policy))
            throw new EngineException("BREACHER_NATIVE_BINDING","Exact native pod enrollment and explicit lifecycle policy required.");
        foreach(var a in abilities){
            var input=binding.BreacherPods[a.Id];ValidateParameters(a.Breacher!);
            var expected=EveBreacherPod.Read(binding.Snapshot.Graph,a.Id);
            var traces=EveBreacherPod.Evaluate(a.Id,new DogmaEvaluator(binding.Snapshot.Graph));
            if(input.RuleVersion!=EveBreacherPod.RuleVersion||input.Source!=binding.Snapshot.Source||input.FitHash!=binding.Snapshot.FitHash
                ||input.ModuleId!=a.Id||Wire.Hash(input.Request)!=input.FitHash||Wire.Hash(input.Inputs)!=Wire.Hash(traces)
                ||input.Parameters!=expected||a.Breacher!=expected||a.Mechanism!="breacherPod"||a.Damage!=0||a.DamageProfile is not null||a.MissileApplication is not null
                ||a.CycleUs!=expected.CycleUs||a.Range!=expected.RangeMeters||a.CapacitorCost!=expected.CapacitorCostGJ
                ||a.MissileHp!=expected.ProjectileHitpoints||a.MissileSpeed!=expected.SpeedMetersPerSecond||a.MissileSignatureRadiusMeters!=expected.SignatureRadiusMeters||a.FlightLifetimeUs!=expected.FlightLifetimeUs
                ||a.AmmoPerActivation!=1||a.ReloadSettings is not {} reload||reload.Capacity!=expected.MagazineCapacity||reload.DurationUs!=expected.ReloadUs
                ||binding.ChargeVariants.ContainsKey(a.Id)||binding.ScriptVariants.ContainsKey(a.Id)||binding.WeaponHeat?.Variants.ContainsKey(a.Id)==true)
                throw new EngineException("BREACHER_NATIVE_BINDING","Pod ability differs from its immutable native source receipt.");
        }
    }
    public static void Evaluate(NativeMotionBinding binding,DogmaEvaluator evaluator)
    {
        foreach(var id in binding.BreacherPods.Keys)EveBreacherPod.Evaluate(id,evaluator);
    }
    public static BreacherPodParameters Read(string id,IReadOnlyDictionary<string,DogmaTrace> traces,BreacherPodParameters baseline)
    {
        double M(int key)=>traces["module."+id+"/"+key].Value;
        double C(int key)=>traces["charge."+id+"/"+key].Value;
        long Us(double ms)=>checked((long)Math.Round(ms*1000));
        var p=baseline with{CycleUs=Us(M(51)),CapacitorCostGJ=M(6),SpeedMetersPerSecond=C(37),FlightLifetimeUs=Us(C(281)),
            RangeMeters=AttributeEvaluator.Finite(C(37)*C(281)/1000),DurationUs=Us(C(5735)),DamageCapPerSecond=C(5736),HpPercentagePerSecond=C(5737)};
        ValidateParameters(p);return p;
    }
    public static string? TargetFailure(WorldState world,ShipState source,ShipState? target)
    {
        if(target is null)return "TARGET_UNAVAILABLE";
        if(target.Id==source.Id)return "SELF_TARGET_FORBIDDEN";
        if(target.Defense is null||!world.FittingGraphs.TryGetValue(target.Id,out var native))return "BREACHER_NATIVE_TARGET_REQUIRED";
        var type=native.Snapshot.Graph.Items.Single(i=>i.Id=="ship");
        return BreacherPodTargets.Allowed(type.CategoryId,type.GroupId,type.TypeId)?null:"BREACHER_TARGET_WHITELIST";
    }
    public static IEnumerable<BreacherView> Observe(WorldState world,string team)
    {
        var known=world.Ships.Where(s=>SensorSystem.Visible(world,team,s)).Select(s=>s.Id).ToHashSet(StringComparer.Ordinal);
        return world.BreacherAttachments.Where(a=>a.Status=="active"&&known.Contains(a.TargetId)).OrderBy(a=>a.AttachmentSequence)
            .Select(a=>new BreacherView(a.Id,a.TargetId,known.Contains(a.SourceId)?a.SourceId:null,known.Contains(a.SourceId)?a.AbilityId:null,
                a.ExpiresAtUs,a.Parameters.DamageCapPerSecond,a.Parameters.HpPercentagePerSecond));
    }
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool valid)
    {
        if(!valid)throw new EngineException("CHECKPOINT_BREACHER","Pod, attachment, clock or HP-only history differs.");
    }
    public static void ValidateShape(WorldState world)
    {
        Need(world.BreacherAttachments is not null&&world.BreacherTicks is not null&&world.BreacherClocks is not null);
        Need(world.BreacherAttachments.All(a=>a is not null&&a.Parameters is not null)
            &&world.BreacherTicks.All(t=>t is not null&&t.Candidates is {Count:>0}&&t.Candidates.All(c=>c is not null)
                &&t.Capacities is not null&&t.ReceiverTrace is not null&&t.Damage is {Defense:{Layers:{Count:3}},Layers:not null}
                &&t.Damage.Defense.Layers.All(l=>l is not null)&&t.Damage.Layers.All(l=>l is not null))
            &&world.BreacherClocks.Values.All(c=>c is not null));
    }
    public static void ValidateHistory(WorldState world,WorldState initial)
    {
        ValidateShape(world);
        if(!WorldReplay.BreacherRequired(initial))Need(world.BreacherAttachments!.Count==0&&world.BreacherTicks!.Count==0&&world.BreacherClocks!.Count==0);
        Need(world.BreacherAttachments!.Count<=50000&&world.BreacherTicks!.Count<=100000&&world.BreacherAttachments.Select(a=>a.Id).Distinct().Count()==world.BreacherAttachments.Count);
        Need(world.BreacherAttachments.Count==0||WorldReplay.Required(initial));
        foreach(var a in world.BreacherAttachments){
            var projectile=world.Missiles.SingleOrDefault(m=>m.Id==a.ProjectileId);
            Need(projectile is {Status:"impacted",Breacher:not null}&&projectile.Breacher==a.Parameters&&projectile.SourceId==a.SourceId&&projectile.AbilityId==a.AbilityId&&projectile.TargetId==a.TargetId&&projectile.ActivationId==a.ActivationId);
            Need(a.AttachedAtUs>=projectile!.LaunchedAtUs&&a.AttachedAtUs<projectile.ExpiresAtUs&&a.AttachmentSequence>0&&a.AttachmentSequence<=world.EventSequence&&a.ExpiresAtUs==a.AttachedAtUs+a.Parameters.DurationUs);
            Need(a.Status is "active" or "ended");
            if(a.Status=="active")Need(a.ExpiresAtUs>world.TimeUs&&a.EndedAtUs is null&&a.EndSequence is null&&a.EndReason is null&&!world.Ships.Single(s=>s.Id==a.TargetId).Destroyed);
            else Need(a.EndedAtUs>=a.AttachedAtUs&&a.EndedAtUs<=world.TimeUs&&a.EndSequence>a.AttachmentSequence&&a.EndSequence<=world.EventSequence&&a.EndReason is "EXPIRED" or "TARGET_DESTROYED");
        }
        foreach(var (id,clock) in world.BreacherClocks!)Need(clock is not null&&clock.TargetId==id&&initial.Ships.Any(s=>s.Id==id)&&clock.TicksIssued==world.BreacherTicks!.Count(t=>t.TargetId==id)&&clock.NextTickAtUs>=0);
        foreach(var t in world.BreacherTicks!){
            Need(t.TimeUs<=world.TimeUs&&t.Sequence<=world.EventSequence&&t.Candidates.Count>0&&world.BreacherAttachments.Any(a=>a.Id==t.AttachmentId&&a.TargetId==t.TargetId&&a.SourceId==t.SourceId&&a.AbilityId==t.AbilityId&&a.ActivationId==t.ActivationId));
            Need(t.Capacities.SequenceEqual(t.Damage.Defense.Layers.Select(l=>l.Capacity))&&t.ReceiverTrace.Key=="ship/6255"&&t.ReceiverTrace.Value==t.Damage.ReceiverMultiplier);
        }
    }
}
