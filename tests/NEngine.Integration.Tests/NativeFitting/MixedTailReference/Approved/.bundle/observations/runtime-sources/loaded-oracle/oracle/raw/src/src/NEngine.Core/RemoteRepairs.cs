namespace NEngine.Core;

public sealed record RemoteAssistanceSettings(bool Allowed=true,double Multiplier=1);
public sealed record RemoteRepairRange(double OptimalMeters,double FalloffMeters)
{
    public double MaximumMeters=>AttributeEvaluator.Finite(OptimalMeters+3*FalloffMeters);
}
public sealed record RemoteRepairApplication(double DistanceMeters,RemoteRepairRange Range,double RangeMultiplier,double ReceiverMultiplier,
    double NominalAmount,double EffectiveAmount,string RuleVersion=RemoteRepairMath.RuleVersion);
public sealed record RepairRecipientSample(long EffectSequence,RemoteAssistanceSettings Settings,IReadOnlyList<string> EffectIds);
public sealed record RepairSpatialSample(long TimeUs,Vec3 SourcePosition,Vec3 TargetPosition,RemoteRepairApplication Application)
{
    public RepairRecipientSample? Recipient { get; init; }
}

public static class RemoteRepairReceiverSystem
{
    public static bool Eligible(EffectChannel channel)=>channel is EffectChannel.RemoteRepairReceived or EffectChannel.RemoteRepairInhibit or EffectChannel.InterdictionEmission;
    public static bool Eligible(EffectState effect)=>Eligible(effect.Channel)||effect.CommandBurst?.Selectors.Any(s=>s.Scope=="ship"&&s.AttributeId==2116)==true;
    public static RepairRecipientSample Sample(WorldState world,ShipState target)
    {
        var view=EffectSystem.Query(world,target.Id);
        return new(world.EventSequence,view.RemoteAssistance,world.Effects.Where(e=>e.TargetId==target.Id&&e.Status=="active"&&Eligible(e))
            .Select(e=>e.Id).Order(StringComparer.Ordinal).ToArray());
    }
    public static RemoteAssistanceSettings ValidateSample(WorldState world,ShipState target,RepairSpatialSample spatial,long cause)
    {
        var sample=spatial.Recipient;
        if(sample is null||sample.Settings is null||sample.EffectIds is null||sample.EffectIds.Count>50000
            ||sample.EffectSequence<cause||sample.EffectSequence>world.EventSequence)
            throw new EngineException("CHECKPOINT_REPAIR","Invalid recipient sample identity.");
        var relevant=world.Effects.Where(e=>e.TargetId==target.Id&&Eligible(e)).ToArray();
        if(relevant.Any(e=>e.StartedAtUs<spatial.TimeUs&&e.StartEventSequence>sample.EffectSequence
            ||e.StartedAtUs>spatial.TimeUs&&e.StartEventSequence<=sample.EffectSequence
            ||e.EndedAtUs<spatial.TimeUs&&e.EndEventSequence>sample.EffectSequence
            ||e.EndedAtUs>spatial.TimeUs&&e.EndEventSequence<=sample.EffectSequence))
            throw new EngineException("CHECKPOINT_REPAIR","Recipient event position contradicts sample time.");
        var effects=relevant.Where(e=>
            e.StartEventSequence<=sample.EffectSequence&&(e.EndEventSequence is null||e.EndEventSequence>sample.EffectSequence))
            .OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
        if(!sample.EffectIds.SequenceEqual(effects.Select(e=>e.Id))||effects.Any(e=>e.StartedAtUs>spatial.TimeUs||e.EndedAtUs<spatial.TimeUs))
            throw new EngineException("CHECKPOINT_REPAIR","Recipient effects disagree with historical lifecycle.");
        if(CycleModeRuntime.All(world).Any(p=>p.SourceId==target.Id&&(
            p.StartedAtUs<spatial.TimeUs&&p.ActivationSequence>sample.EffectSequence
            ||p.StartedAtUs>spatial.TimeUs&&p.ActivationSequence<=sample.EffectSequence
            ||p.EndedAtUs<spatial.TimeUs&&p.EndSequence>sample.EffectSequence
            ||p.EndedAtUs>spatial.TimeUs&&p.EndSequence<=sample.EffectSequence)))
            throw new EngineException("CHECKPOINT_REPAIR","Recipient mode event position contradicts sample time.");
        // Sample stores the last emitted event; native history uses an exclusive cursor.
        var historical=world with{Effects=effects.Select(e=>e with{Status="active"}).ToList()};
        var expected=EffectSystem.Query(ScriptSwitching.Historical(historical,checked(sample.EffectSequence+1)),target.Id).RemoteAssistance;
        if(expected!=sample.Settings||!expected.Allowed)
            throw new EngineException("CHECKPOINT_REPAIR","Recipient settings differ from historical effects.");
        return expected;
    }
}

/// <summary>Continuous falloff effectiveness, not a random repair hit roll.</summary>
public static class RemoteRepairMath
{
    public const string RuleVersion="remote-repair-falloff-v1";
    public static void ValidateReceiver(RemoteAssistanceSettings? receiver)
    {
        if(receiver is null||!double.IsFinite(receiver.Multiplier)||receiver.Multiplier is <0 or >10)
            throw new EngineException("REMOTE_ASSISTANCE","A finite nonnegative bounded received-repair multiplier is required; one means no impedance.");
    }
    public static RemoteRepairApplication Apply(double amount,double distance,double optimal,double falloff,double receiverMultiplier=1)
    {
        if(new[]{amount,distance,optimal,falloff}.Any(x=>!double.IsFinite(x)||x<0)||optimal>1e9||falloff>1e9)
            throw new EngineException("REMOTE_REPAIR_APPLICATION","Finite nonnegative amount, distance, optimal and falloff required.");
        ValidateReceiver(new(true,receiverMultiplier));
        var range=new RemoteRepairRange(optimal,falloff);
        var factor=distance<=optimal?1:distance>range.MaximumMeters||falloff==0?0:Math.Pow(.5,Math.Pow((distance-optimal)/falloff,2));
        return new(distance,range,factor,receiverMultiplier,amount,AttributeEvaluator.Finite(amount*factor*receiverMultiplier));
    }
}
