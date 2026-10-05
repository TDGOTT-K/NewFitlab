namespace NEngine.Core;

public sealed record RepairDefinition(string Layer,string Targeting,string Timing,string AmountRef,string AmountSampling="activation",string? FalloffRef=null);
public sealed record RepairPayload(string Layer,string Targeting,string Timing,double Amount,string AmountSampling="activation",double? FalloffMeters=null);
public sealed record RepairSample(long TimeUs,long EffectSequence,string? ModeId,double Amount,IReadOnlyList<string> EffectIds,long ModeRevision=0);
public sealed record RepairState
{
    public required string Id { get; init; }
    public required string CauseId { get; init; }
    public required string SourceId { get; init; }
    public required string AbilityId { get; init; }
    public required string TargetId { get; init; }
    public required RepairPayload Payload { get; init; }
    public required RepairSample ActivationSample { get; init; }
    public RepairSample? ResolutionSample { get; set; }
    public RepairSpatialSample? ApplicationSample { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AncillaryRepairPayment? AncillaryPayment { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MutadaptiveRepairPayment? MutadaptivePayment { get; init; }
    public string? ModeId { get; init; }
    public long StartedAtUs { get; init; }
    public long DueAtUs { get; init; }
    public double Range { get; init; }
    public string Status { get; set; } = "pending";
    public long? ResolvedAtUs { get; set; }
    public string? Reason { get; set; }
}
public sealed record RepairOutcome(string RepairId,string SourceId,string TargetId,string AbilityId,string CauseId,
    string Layer,string Status,string? Reason,double? Requested,double Applied,double Wasted,double? Before,double? After)
{
    public RepairSample? Sample { get; init; }
    public RepairSpatialSample? ApplicationSample { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AncillaryRepairPayment? AncillaryPayment { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MutadaptiveRepairPayment? MutadaptivePayment { get; init; }
}

public static class RepairSystem
{
    public const string RuleVersion="paid-repair-cycle-v7";
    public static string? ChannelLayer(EffectChannel channel)=>channel switch{
        EffectChannel.ShieldRepairAmount=>"shield",EffectChannel.ArmorRepairAmount=>"armor",EffectChannel.HullRepairAmount=>"hull",_=>null};
    public static bool Eligible(EffectChannel channel,AbilityState ability)=>ChannelLayer(channel) is string layer&&ability.Repair?.Layer==layer;
    public static double Rate(double amount,double cycleSeconds)
    {
        if(!double.IsFinite(amount)||amount<0||!double.IsFinite(cycleSeconds)||cycleSeconds<=0)throw new EngineException("REPAIR_RATE","Finite nonnegative amount and positive cycle required.");
        return AttributeEvaluator.Finite(amount/cycleSeconds);
    }
    public static bool Self(AbilityState ability)=>ability.Repair?.Targeting=="self";
    public static void ValidatePayload(RepairPayload p)
    {
        if(p.Layer is not ("shield" or "armor" or "hull") || p.Targeting is not ("self" or "remote")
            || p.Timing is not ("start" or "end") || p.AmountSampling is not ("activation" or "completion") || !double.IsFinite(p.Amount) || p.Amount<=0 || p.Amount>1e9
            ||p.FalloffMeters is double falloff&&(p.Targeting!="remote"||!double.IsFinite(falloff)||falloff is <0 or >1e9))
            throw new EngineException("REPAIR_DEFINITION","Explicit layer, self/remote, start/end and positive bounded repair amount required.");
    }
    public static string? TargetFailure(WorldState world,ShipState source,ShipState? target,RepairPayload payload,double range)
    {
        if(source.Destroyed)return "SOURCE_DESTROYED";
        if(!DroneSystem.InSpace(source))return "SOURCE_NOT_IN_SPACE";
        if(target is null||!DroneSystem.InSpace(target))return "TARGET_UNAVAILABLE";
        if(target.Fighter is not null)return "FIGHTER_REPAIR_UNSUPPORTED";
        if(target.Defense is null)return "LAYERED_TARGET_REQUIRED";
        if(payload.Targeting=="self")return target.Id==source.Id ? null : "SELF_TARGET_REQUIRED";
        if(target.Id==source.Id)return "REMOTE_TARGET_REQUIRED";
        if(world.NativeDrones.GetValueOrDefault(source.Id)?.Body.RepairDrone is not null&&source.Drone?.Settings.OwnerId==target.Id)return "UTILITY_DRONE_OWNER_REPAIR_FORBIDDEN";
        if(!EffectSystem.Query(world,target.Id).RemoteAssistance.Allowed)return "ASSISTANCE_BLOCKED";
        if(EffectSystem.LockFailure(world,source,target) is string failure)return failure;
        if(!source.Locks.TryGetValue(target.Id,out var at)||at>world.TimeUs)return "TARGET_NOT_LOCKED";
        return (target.Position-source.Position).Length()>new RemoteRepairRange(range,payload.FalloffMeters??0).MaximumMeters ? "OUT_OF_RANGE" : null;
    }
    private static RepairSample Sample(ShipState source,AbilityState ability,long time,long sequence)=>new(time,sequence,source.CurrentModeId,
        source.Capabilities!.Abilities[ability.Id].RepairAmount??throw new EngineException("REPAIR_SAMPLE","Effective repair amount required."),
        source.Capabilities.Contributions.Where(e=>Eligible(e.Channel,ability)).Select(e=>e.EffectId).Order(StringComparer.Ordinal).ToArray(),source.ModeSwitches);
    public static RepairState Schedule(ActivationContext c)=>new() {
        Id="repair-"+c.ActivationId,CauseId=c.ActivationId,SourceId=c.Source.Id,AbilityId=c.Ability.Id,TargetId=c.Target!.Id,
        Payload=c.Ability.Repair!,AncillaryPayment=c.AncillaryPayment,MutadaptivePayment=c.MutadaptivePayment,ModeId=c.Source.CurrentModeId,Range=c.Ability.Range,StartedAtUs=c.TimeUs,
        ActivationSample=Sample(c.Source,c.Ability,c.TimeUs,long.Parse(c.ActivationId,System.Globalization.CultureInfo.InvariantCulture)-1),
        DueAtUs=checked(c.TimeUs+(c.Ability.Repair!.Timing=="end"?c.Ability.CycleUs:0))
    };
    public static List<RepairOutcome> Resolve(WorldState world)
    {
        var outcomes=new List<RepairOutcome>();
        foreach(var repair in world.Repairs.Where(r=>r.Status=="pending").OrderBy(r=>r.DueAtUs).ThenBy(r=>r.Id,StringComparer.Ordinal))
        {
            var source=world.Ships.Single(s=>s.Id==repair.SourceId);var target=world.Ships.Single(s=>s.Id==repair.TargetId);
            var failure=ModuleThermal.IsBurned(source,repair.AbilityId)?"MODULE_BURNED_OUT":TargetFailure(world,source,target,repair.Payload,repair.Range);
            if(failure is null && repair.DueAtUs>world.TimeUs)continue;
            repair.ResolvedAtUs=world.TimeUs;repair.Reason=failure;
            if(failure is not null) {
                repair.Status="cancelled";
                var known=repair.Payload.AmountSampling=="activation"?repair.ActivationSample:null;
                outcomes.Add(new(repair.Id,source.Id,target.Id,repair.AbilityId,repair.CauseId,repair.Payload.Layer,repair.Status,failure,known?.Amount,0,0,null,null){Sample=known,AncillaryPayment=repair.AncillaryPayment,MutadaptivePayment=repair.MutadaptivePayment});
                continue;
            }
            var index=target.Defense!.Layers.FindIndex(l=>l.Name==repair.Payload.Layer);var layer=target.Defense.Layers[index];
            var sampleSource=source;
            if(repair.Payload.AmountSampling=="completion"&&(source.WeaponOverload.ContainsKey(repair.AbilityId)||repair.AncillaryPayment is not null||repair.MutadaptivePayment is not null)){
                var cause=long.Parse(repair.CauseId,System.Globalization.CultureInfo.InvariantCulture);
                var paid=NativeMutadaptiveRepair.PaidContext(NativeAncillaryRepair.PaidContext(WeaponOverload.PaidContext(world,source.Id,repair.AbilityId,cause),source.Id,repair.AbilityId,cause),source.Id,repair.AbilityId,cause);
                sampleSource=source with{Capabilities=EffectSystem.Query(paid,source.Id)};
            }
            repair.ResolutionSample=repair.Payload.AmountSampling=="activation"?repair.ActivationSample:
                Sample(sampleSource,source.Abilities.Single(a=>a.Id==repair.AbilityId),world.TimeUs,world.EventSequence);
            var amount=repair.ResolutionSample.Amount;
            if(repair.Payload.Targeting=="remote"){
                var recipient=RemoteRepairReceiverSystem.Sample(world,target);
                var application=RemoteRepairMath.Apply(amount,(target.Position-source.Position).Length(),repair.Range,repair.Payload.FalloffMeters??0,recipient.Settings.Multiplier);
                repair.ApplicationSample=new(world.TimeUs,source.Position,target.Position,application){Recipient=recipient};amount=application.EffectiveAmount;
            }
            var applied=Math.Min(amount,layer.Capacity-layer.Hitpoints);
            var before=layer.Hitpoints;var previousShield=target.Defense.Layers[0].Hitpoints;
            target.Defense=target.Defense with{Layers=target.Defense.Layers.Select((l,i)=>i==index ? l with{Hitpoints=before+applied}:l).ToList()};
            target.Hitpoints=target.Defense.TotalHitpoints;ResourceSystem.ShieldChanged(target,previousShield,world.TimeUs);
            repair.Status="applied";
            outcomes.Add(new(repair.Id,source.Id,target.Id,repair.AbilityId,repair.CauseId,repair.Payload.Layer,repair.Status,null,amount,applied,amount-applied,before,before+applied){Sample=repair.ResolutionSample,ApplicationSample=repair.ApplicationSample,AncillaryPayment=repair.AncillaryPayment,MutadaptivePayment=repair.MutadaptivePayment});
        }
        return outcomes;
    }
    public static void Validate(WorldState world)
    {
        if(world.Repairs.Count>50000||world.Repairs.Select(r=>r.Id).Distinct().Count()!=world.Repairs.Count)
            throw new EngineException("CHECKPOINT_REPAIR","Duplicate repairs or budget exceeded.");
        NativeAncillaryRepair.ValidatePayments(world);
        foreach(var r in world.Repairs)
        {
            var source=world.Ships.FirstOrDefault(s=>s.Id==r.SourceId);var target=world.Ships.FirstOrDefault(s=>s.Id==r.TargetId);
            var ability=source?.Abilities.FirstOrDefault(a=>a.Id==r.AbilityId);
            if(source is null||target is null||ability?.Repair is null||r.Payload!=ability.Repair
                ||r.Id!="repair-"+r.CauseId||!long.TryParse(r.CauseId,out var cause)||cause<=0||cause>world.EventSequence
                ||r.StartedAtUs<0||r.StartedAtUs>world.TimeUs||r.ModeId is not null&&!source.Modes.Any(m=>m.Id==r.ModeId))
                throw new EngineException("CHECKPOINT_REPAIR","Invalid repair identity or sampled payload.");
            var sampledWorld=world with{Ships=world.Ships.Select(s=>s.Id==source.Id?s with{CurrentModeId=r.ModeId}:s).ToList()};
            if(world.NativeDrones.ContainsKey(source.Id))sampledWorld=NativeModeRuntime.Historical(NativeDroneRuntime.Historical(sampledWorld,cause),cause);
            // Paid timing uses bursts present before activation, including subsequently expired sources.
            // Amount-only effects retain their separate sample history below.
            var timingWorld=NativeMutadaptiveRepair.PaidContext(NativeAncillaryRepair.PaidContext(CommandBursts.SourceSample(ScriptSwitching.Historical(sampledWorld,cause),cause),source.Id,ability.Id,cause),source.Id,ability.Id,cause);
            var stats=EffectSystem.Query(timingWorld,source.Id).Abilities[ability.Id];
            if(r.ActivationSample is null||r.ActivationSample.TimeUs!=r.StartedAtUs||r.ActivationSample.EffectSequence!=cause-1||r.ActivationSample.ModeId!=r.ModeId)
                throw new EngineException("CHECKPOINT_REPAIR","Invalid activation sample identity.");
            ValidateSample(world,source,ability,r.ActivationSample,cause);
            if(r.Status=="applied"){
                if(r.ResolutionSample is not {} sample
                    ||r.Payload.AmountSampling=="activation"&&Wire.Hash(sample)!=Wire.Hash(r.ActivationSample)
                    ||r.Payload.AmountSampling=="completion"&&(sample.TimeUs!=r.ResolvedAtUs||sample.EffectSequence<cause))
                    throw new EngineException("CHECKPOINT_REPAIR","Invalid resolution sample identity.");
                ValidateSample(world,source,ability,sample,cause);
            }else if(r.ResolutionSample is not null)throw new EngineException("CHECKPOINT_REPAIR","Unresolved or cancelled repair has a resolution sample.");
            if(r.Status=="applied"&&r.Payload.Targeting=="remote"){
                if(r.ApplicationSample is not {} spatial||spatial.TimeUs!=r.ResolvedAtUs||spatial.SourcePosition is null||spatial.TargetPosition is null)
                    throw new EngineException("CHECKPOINT_REPAIR","Invalid remote repair application sample.");
                WorldFactory.CheckVector(spatial.SourcePosition);WorldFactory.CheckVector(spatial.TargetPosition);
                var receiver=RemoteRepairReceiverSystem.ValidateSample(world,target,spatial,cause);
                if(r.Payload.AmountSampling=="completion"&&spatial.Recipient!.EffectSequence!=r.ResolutionSample!.EffectSequence)
                    throw new EngineException("CHECKPOINT_REPAIR","Source and recipient delivery samples must share an event position.");
                var expected=RemoteRepairMath.Apply(r.ResolutionSample!.Amount,(spatial.TargetPosition-spatial.SourcePosition).Length(),r.Range,r.Payload.FalloffMeters??0,receiver.Multiplier);
                if(Wire.Hash(expected)!=Wire.Hash(spatial.Application)||expected.DistanceMeters>expected.Range.MaximumMeters)
                    throw new EngineException("CHECKPOINT_REPAIR","Remote repair application differs from sampled geometry or recipient.");
            }else if(r.ApplicationSample is not null)throw new EngineException("CHECKPOINT_REPAIR","No spatial application belongs to this repair state.");
            if(r.Range!=stats.Range||r.DueAtUs!=r.StartedAtUs+(r.Payload.Timing=="end"?stats.CycleUs:0)
                ||r.Status is not ("pending" or "applied" or "cancelled")
                ||world.NativeDrones.GetValueOrDefault(source.Id)?.Body.RepairDrone is not null&&source.Drone?.Settings.OwnerId==target.Id
                ||r.Payload.Targeting=="self"&&r.SourceId!=r.TargetId||r.Payload.Targeting=="remote"&&r.SourceId==r.TargetId
                ||r.Status=="pending"&&(r.DueAtUs<=world.TimeUs||r.ResolvedAtUs is not null||r.Reason is not null||TargetFailure(world,source,target,r.Payload,r.Range) is not null)
                ||r.Status!="pending"&&(r.ResolvedAtUs is null||r.ResolvedAtUs<r.StartedAtUs||r.ResolvedAtUs>world.TimeUs)
                ||r.Status=="applied"&&(r.ResolvedAtUs!=r.DueAtUs||r.Reason is not null)
                ||r.Status=="cancelled"&&string.IsNullOrWhiteSpace(r.Reason))
                throw new EngineException("CHECKPOINT_REPAIR","Invalid repair timing or lifecycle.");
        }
    }
    private static void ValidateSample(WorldState world,ShipState source,AbilityState ability,RepairSample sample,long paidActivation)
    {
        var history=world.ModeHistory.Where(h=>h.ShipId==source.Id).ToArray();
        if(sample.TimeUs<0||sample.TimeUs>world.TimeUs||sample.EffectSequence<0||sample.EffectSequence>world.EventSequence
            ||sample.EffectIds is null||sample.EffectIds.Count>50000
            ||sample.ModeRevision<0||sample.ModeRevision>history.Length
            ||!double.IsFinite(sample.Amount)||sample.Amount is <0 or >1e9
            ||(sample.ModeId is null?source.Modes.Count!=0:!source.Modes.Any(m=>m.Id==sample.ModeId)))
            throw new EngineException("CHECKPOINT_REPAIR","Invalid sample time, mode or amount.");
        var mode=sample.ModeRevision==0?source.InitialModeId:history[(int)sample.ModeRevision-1].Current;
        var expectedRevision=history.LastOrDefault(h=>h.TimeUs<=sample.TimeUs&&h.EffectSequence<=sample.EffectSequence)?.Revision??0;
        if(sample.ModeRevision!=expectedRevision||mode!=sample.ModeId||sample.ModeRevision>0&&history[(int)sample.ModeRevision-1].TimeUs>sample.TimeUs
            ||sample.ModeRevision<history.Length&&history[(int)sample.ModeRevision].TimeUs<sample.TimeUs)
            throw new EngineException("CHECKPOINT_REPAIR","Sample mode differs from mode transition history.");
        var effects=world.Effects.Where(e=>e.TargetId==source.Id&&Eligible(e.Channel,ability)
            &&e.StartEventSequence<=sample.EffectSequence&&(e.EndEventSequence is null||e.EndEventSequence>sample.EffectSequence))
            .OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
        if(!sample.EffectIds.SequenceEqual(effects.Select(e=>e.Id))||effects.Any(e=>e.StartedAtUs>sample.TimeUs||e.EndedAtUs<sample.TimeUs))
            throw new EngineException("CHECKPOINT_REPAIR","Sample effects disagree with recorded lifecycle positions.");
        // Typed DBuffs modify the native graph, separately from scalar repair contribution IDs.
        var historical=world with{Ships=world.Ships.Select(s=>s.Id==source.Id?s with{CurrentModeId=sample.ModeId}:s).ToList(),
            Effects=effects.Concat(world.Effects.Where(e=>e.TargetId==source.Id&&e.CommandBurst is not null
                &&e.StartEventSequence<=sample.EffectSequence&&(e.EndEventSequence is null||e.EndEventSequence>sample.EffectSequence)))
                .Select(e=>e with{Status="active"}).ToList()};
        if(world.NativeDrones.ContainsKey(source.Id))historical=NativeModeRuntime.Historical(NativeDroneRuntime.Historical(historical,sample.EffectSequence+1),sample.EffectSequence+1);
        var paid=NativeMutadaptiveRepair.PaidContext(NativeAncillaryRepair.PaidContext(WeaponOverload.PaidContext(ScriptSwitching.Historical(historical,sample.EffectSequence+1),source.Id,ability.Id,paidActivation),source.Id,ability.Id,paidActivation),source.Id,ability.Id,paidActivation);
        if(EffectSystem.Query(paid,source.Id).Abilities[ability.Id].RepairAmount!=sample.Amount)
            throw new EngineException("CHECKPOINT_REPAIR","Sample amount differs from its mode and effect history.");
    }
}
