using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record RechargeTiming(long TimeUs,double Seconds,double Capacity,IReadOnlyList<string> EffectIds,long EventSequence,
    string CapacityPolicy=RechargeTimingSystem.CapacityPolicy,string RuleVersion=ResourceSystem.RuleVersion);
public sealed record RechargeTimingChange(string Resource,double Amount,double BeforeSeconds,RechargeTiming Timing)
{
    public double BeforeAmount { get; init; }
    public double BeforeCapacity { get; init; }
    public double ParameterAmountDelta=>Amount-BeforeAmount;
}

/// <summary>Piecewise analytic recharge: retain absolute amount, clamping only to a smaller capacity.</summary>
public static class RechargeTimingSystem
{
    public const string CapacityPolicy="preserve-absolute-clamp-v1";
    public static string? Attribute(EffectChannel channel)=>channel switch {
        EffectChannel.CapacitorRechargeTime=>"capacitorRechargeTime",EffectChannel.ShieldRechargeTime=>"shieldRechargeTime",
        EffectChannel.CapacitorCapacity=>"capacitorCapacity",EffectChannel.ShieldCapacity=>"shieldCapacity",_=>null };
    public static int NativeAttribute(EffectChannel channel)=>channel switch {
        EffectChannel.CapacitorRechargeTime=>55,EffectChannel.ShieldRechargeTime=>479,EffectChannel.CapacitorCapacity=>482,EffectChannel.ShieldCapacity=>263,
        _=>throw new EngineException("RESOURCE_CHANNEL","Unknown resource channel.")};
    public static bool IsTime(EffectChannel channel)=>channel is EffectChannel.CapacitorRechargeTime or EffectChannel.ShieldRechargeTime;
    public static EffectChannel CapacityChannel(EffectChannel resource)=>resource==EffectChannel.CapacitorRechargeTime?EffectChannel.CapacitorCapacity:EffectChannel.ShieldCapacity;
    public static RechargeState? Resource(ShipState ship,EffectChannel channel)=>channel switch {
        EffectChannel.CapacitorRechargeTime or EffectChannel.CapacitorCapacity=>ship.CapacitorRecharge,
        EffectChannel.ShieldRechargeTime or EffectChannel.ShieldCapacity=>ship.ShieldRecharge,_=>null};
    public static double Baseline(RechargeState resource,EffectChannel channel)=>IsTime(channel)?resource.Definition.RechargeSeconds:resource.Definition.Capacity;
    public static string Unit(EffectChannel channel)=>IsTime(channel)?"s":channel==EffectChannel.CapacitorCapacity?"gj":"hp";
    public static int NativeUnit(EffectChannel channel)=>IsTime(channel)?101:channel==EffectChannel.CapacitorCapacity?114:113;
    public static double NativeValue(double value,EffectChannel channel)=>IsTime(channel)?value/1000:value;
    public static string? TargetFailure(ShipState ship,EffectChannel channel)=>Attribute(channel) is null?null:
        channel is EffectChannel.ShieldCapacity or EffectChannel.ShieldRechargeTime&&ship.Fighter?.Settings.MemberShieldRecharge is not null?null:
        Resource(ship,channel) is not {} r||r.Definition.Capacity<=0?"RECHARGE_RESOURCE_REQUIRED":null;
    public static IReadOnlyList<EffectChannel> Resources { get; }=Array.AsReadOnly(new[]{EffectChannel.CapacitorRechargeTime,EffectChannel.ShieldRechargeTime});
    public static IReadOnlyList<EffectChannel> Channels { get; }=Array.AsReadOnly(new[]{EffectChannel.CapacitorRechargeTime,EffectChannel.ShieldRechargeTime,EffectChannel.CapacitorCapacity,EffectChannel.ShieldCapacity});

    public static void ValidateSeconds(double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<=0||seconds>1e9)
            throw new EngineException("RECHARGE_TIMING","Effective recharge time must be finite, positive and at most 1e9 seconds.");
    }
    public static void ValidateCapacity(double capacity)
    {
        if(!double.IsFinite(capacity)||capacity<=0||capacity>1e9)
            throw new EngineException("RESOURCE_CAPACITY","Effective capacity must be finite, positive and at most 1e9.");
    }
    public static double TransitionAmount(double amount,double oldCapacity,double newCapacity)
    {
        ValidateCapacity(oldCapacity);ValidateCapacity(newCapacity);
        if(!double.IsFinite(amount)||amount<0||amount>oldCapacity)
            throw new EngineException("RESOURCE_AMOUNT","Capacity transition requires a bounded current amount.");
        return Math.Min(amount,newCapacity);
    }
    public static void ValidateSample(RechargeTiming timing,long anchorUs,long timeUs,long eventSequence)
    {
        if(timing is null)throw new EngineException("RECHARGE_TIMING_SAMPLE","Recharge timing sample required.");
        ValidateSeconds(timing.Seconds);ValidateCapacity(timing.Capacity);
        if(anchorUs<0||timeUs<anchorUs||eventSequence<0||timing.CapacityPolicy!=CapacityPolicy||timing.RuleVersion!=ResourceSystem.RuleVersion
            ||timing.TimeUs<0||timing.TimeUs>anchorUs||timing.EventSequence<=0||timing.EventSequence>eventSequence
            ||timing.EffectIds is null||timing.EffectIds.Any(string.IsNullOrWhiteSpace)||timing.EffectIds.Count!=timing.EffectIds.Distinct().Count()
            ||!timing.EffectIds.SequenceEqual(timing.EffectIds.Order(StringComparer.Ordinal)))
            throw new EngineException("RECHARGE_TIMING_SAMPLE","Invalid recharge sample time, sequence, policy or ordered effect references.");
    }
    public static IEnumerable<RechargeTimingChange> Reconcile(WorldState world,ShipState ship)
    {
        if(ship.Destroyed)yield break;
        foreach(var channel in Resources)
        {
            var state=Resource(ship,channel);
            if(state is null||state.Definition.Capacity==0)continue;
            var seconds=ship.Capabilities!.Attributes["target/"+Attribute(channel)].Final.Value;
            var capacity=ship.Capabilities.Attributes["target/"+Attribute(CapacityChannel(channel))].Final.Value;
            ValidateSeconds(seconds);
            ValidateCapacity(capacity);
            if(seconds==state.RechargeSeconds&&capacity==state.Capacity)continue;
            var amount=state.At(world.TimeUs);
            var after=TransitionAmount(amount,state.Capacity,capacity);
            var timing=new RechargeTiming(world.TimeUs,seconds,capacity,world.Effects.Where(e=>e.TargetId==ship.Id&&CommandBursts.ResourceSelector(e,channel)&&e.Status=="active")
                .Select(e=>e.Id).Order(StringComparer.Ordinal).ToArray(),world.EventSequence+1);
            var changed=state with{AnchorUs=world.TimeUs,AnchorAmount=after,Timing=timing};
            if(channel==EffectChannel.CapacitorRechargeTime){ship.CapacitorRecharge=changed;ship.Capacitor=after;}
            else{
                ship.ShieldRecharge=changed;
                ship.Defense=ship.Defense! with{Layers=ship.Defense.Layers.Select((l,i)=>i==0?l with{Capacity=capacity,Hitpoints=after}:l).ToList()};
                ship.Hitpoints=ship.Defense.TotalHitpoints;
            }
            yield return new(channel==EffectChannel.CapacitorRechargeTime?"capacitor":"shield",after,state.RechargeSeconds,timing){BeforeAmount=amount,BeforeCapacity=state.Capacity};
        }
    }
    public static void Validate(WorldState world,ShipState ship)
    {
        foreach(var channel in Resources)
        {
            var state=Resource(ship,channel);if(state is null)continue;
            if(state.Timing is {} timing){
                if(state.Definition.Capacity<=0)throw new EngineException("CHECKPOINT_RECHARGE_TIMING","A zero-capacity baseline cannot acquire dynamic recharge parameters.");
                try{ValidateSample(timing,state.AnchorUs,world.TimeUs,world.EventSequence);}
                catch(EngineException e)when(e.Code=="RECHARGE_TIMING_SAMPLE"){throw new EngineException("CHECKPOINT_RECHARGE_TIMING",e.Message);}
                ValidateHistoricalSample(world,ship,channel,timing);
            }
            if(!ship.Destroyed&&state.Definition.Capacity>0&&(state.RechargeSeconds!=ship.Capabilities!.Attributes["target/"+Attribute(channel)].Final.Value
                ||state.Capacity!=ship.Capabilities.Attributes["target/"+Attribute(CapacityChannel(channel))].Final.Value))
                throw new EngineException("CHECKPOINT_RECHARGE_TIMING","Recharge curve differs from current effects.");
        }
    }
    public static void ValidateHistoricalSample(WorldState world,ShipState ship,EffectChannel channel,RechargeTiming timing)
    {
        var selected=world.Effects.Where(e=>timing.EffectIds.Contains(e.Id)).ToList();
        var expectedIds=world.Effects.Where(e=>e.TargetId==ship.Id&&CommandBursts.ResourceSelector(e,channel)&&e.StartEventSequence<timing.EventSequence
            &&(e.EndEventSequence is null||e.EndEventSequence>timing.EventSequence)).Select(e=>e.Id).Order(StringComparer.Ordinal);
        if(!timing.EffectIds.SequenceEqual(expectedIds))throw new EngineException("CHECKPOINT_RECHARGE_TIMING","Timing sample does not contain all effects at its event sequence.");
        if(selected.Count!=timing.EffectIds.Count||selected.Any(e=>e.TargetId!=ship.Id||!CommandBursts.ResourceSelector(e,channel)
            ||e.StartedAtUs>timing.TimeUs||e.ExpiresAtUs<timing.TimeUs||e.EndedAtUs<timing.TimeUs))
            throw new EngineException("CHECKPOINT_RECHARGE_TIMING","Timing sample has invalid effect provenance.");
        var historical=NativeDroneRuntime.Historical(world,timing.EventSequence) with{TimeUs=timing.TimeUs,
            Effects=selected.Select(e=>e with{Status="active"}).ToList()};
        var expected=EffectSystem.Query(historical,ship.Id).Attributes;
        if(expected["target/"+Attribute(channel)].Final.Value!=timing.Seconds||expected["target/"+Attribute(CapacityChannel(channel))].Final.Value!=timing.Capacity)
            throw new EngineException("CHECKPOINT_RECHARGE_TIMING","Resource parameters differ from their sampled graph.");
    }
    public static void NativeOverlay(DogmaGraph graph,IReadOnlyList<EffectState> effects)
    {
        foreach(var effect in effects.Where(e=>Attribute(e.Channel) is not null)){
            var id="external."+effect.Id+".recharge";
            DogmaRuntimeSource.AddPercent(graph,id,effect.Percent,"synthetic_resource_parameter_percent");
            graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,"ship",NativeAttribute(effect.Channel),6,effect.StackingGroup is not null,0,effect.StackingGroup??"default"));
        }
    }
}
