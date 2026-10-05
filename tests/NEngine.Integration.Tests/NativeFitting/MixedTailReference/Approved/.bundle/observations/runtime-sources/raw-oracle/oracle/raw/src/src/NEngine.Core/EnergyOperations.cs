namespace NEngine.Core;

public sealed record EnergyDefinition(string Operation,string Condition,string AmountRef,string? FalloffRef=null);
public sealed record EnergyPayload(string Operation,string Condition,double Amount,double? FalloffMeters=null);
public sealed record EnergyRequest(string SourceId,string TargetId,string AbilityId,string CauseId,EnergyPayload Payload,double? OptimalMeters=null);
public sealed record EnergyDelta(string EntityId,double Before,double After);
public sealed record EnergyOutcome(string SourceId,string TargetId,string AbilityId,string CauseId,string Operation,string Condition,
    double Requested,double Applied,double Unapplied,double SourceBefore,double SourceAfter,double TargetBefore,double TargetAfter,
    double Generated,double Destroyed,string? Reason,string Scope="post_activation_payment_energy_phase")
{
    public EnergyInputs? Inputs { get; init; }
    public double? FalloffMeters { get; init; }
    public EnergyWarfareApplication? Warfare { get; init; }
    public EnergyAssistanceApplication? Assistance { get; init; }
    public double ReceiverBonus { get; init; }
    public IReadOnlyList<EnergyDelta> Deltas=>SourceId==TargetId?[new(SourceId,SourceBefore,SourceAfter)]
        :[new(SourceId,SourceBefore,SourceAfter),new(TargetId,TargetBefore,TargetAfter)];
}

public static class EnergySystem
{
    public const string RuleVersion="energy-operations-v7";
    public static bool Self(AbilityState a)=>a.Energy?.Operation=="inject";
    public static EnergyLimits EvaluateLimits(EnergyPayload payload,EnergyInputs inputs,double multiplier,RemoteAssistanceSettings? assistance=null)
    {
        ValidatePayload(payload);inputs.Validate();EnergyWarfare.Validate(multiplier);
        if(inputs.SourceResourcePolicy=="unused_native_fighter_neutralizer"&&(payload.Operation!="neutralize"||payload.Condition!="always"))
            throw new EngineException("ENERGY_SOURCE_POLICY","Unused source bookkeeping is exclusive to native fighter neutralization.");
        var hostile=payload.Operation is "neutralize" or "nosferatu";
        if(!hostile&&multiplier!=1)throw new EngineException("ENERGY_WARFARE_VALUE","Assistance cannot apply a hostile receiver multiplier.");
        if((payload.Operation=="transmit")!=(assistance is not null))throw new EngineException("ENERGY_ASSISTANCE","Transmission requires explicit assistance inputs, other operations must omit them.");
        if(assistance is not null)RemoteRepairMath.ValidateReceiver(assistance);
        if((payload.FalloffMeters is not null)!=(inputs.Range is not null)||inputs.Range is {} range&&range.FalloffMeters!=payload.FalloffMeters)
            throw new EngineException("ENERGY_RANGE_INPUT","Ranged operation requires matching captured geometry.");
        var afterResistance=payload.Amount*multiplier;
        var afterAssistance=assistance is null?afterResistance:assistance.Allowed?payload.Amount*assistance.Multiplier:0;
        var bonus=Math.Max(0,afterAssistance-afterResistance);var impeded=Math.Max(0,afterResistance-afterAssistance);
        var effective=afterAssistance*(inputs.Range?.Multiplier??1);
        var condition=payload.Condition switch{
            "always"=>true,"source_amount_lower"=>inputs.SourceAmount<inputs.TargetAmount,
            _=>inputs.SourceFraction is double source&&inputs.TargetFraction is double target&&source<target};
        var ceiling=payload.Operation switch{
            "neutralize"=>inputs.TargetAmount,"nosferatu"=>Math.Min(inputs.TargetAmount,inputs.SourceHeadroom),_=>inputs.TargetHeadroom};
        var applied=condition?Math.Min(effective,ceiling):0;
        var reason=assistance is {Allowed:false}?"ASSISTANCE_BLOCKED":inputs.Range is {InRange:false}?"OUT_OF_RANGE":!condition?payload.Condition=="source_amount_lower"?"NOS_AMOUNT_CONDITION":"NOS_FRACTION_CONDITION":applied!=0?null:assistance is {Multiplier:0}?"ASSISTANCE_IMPEDED":hostile&&multiplier==0?"ENERGY_WARFARE_BLOCKED":
            payload.Operation=="neutralize"||payload.Operation=="nosferatu"&&inputs.TargetAmount==0?"TARGET_EMPTY":"RECIPIENT_FULL";
        return new(effective,condition,ceiling,applied,payload.Amount-afterResistance,condition?0:effective,condition?effective-applied:0,reason,afterResistance,afterAssistance-effective,afterAssistance,bonus,impeded,Math.Max(payload.Amount,afterAssistance));
    }
    public static void ValidatePayload(EnergyPayload p)
    {
        if(p.Operation is not ("neutralize" or "nosferatu" or "transmit" or "inject")
            ||p.Condition is not ("always" or "source_fraction_lower" or "source_amount_lower")
            ||p.Condition!="always"&&p.Operation!="nosferatu"
            ||!double.IsFinite(p.Amount)||p.Amount<=0||p.Amount>1e9)
            throw new EngineException("ENERGY_DEFINITION","Explicit supported operation, condition and positive GJ amount required.");
        if(p.FalloffMeters is double falloff){
            if(p.Operation=="inject")throw new EngineException("ENERGY_DEFINITION","Self injection cannot have a remote falloff.");
            _=EnergyRange.Maximum(0,falloff);
        }
    }
    public static string? TargetFailure(WorldState world,ShipState source,ShipState? target,EnergyPayload p,double range)
    {
        if(source.Destroyed)return "SOURCE_DESTROYED";
        if(!DroneSystem.InSpace(source))return "SOURCE_NOT_IN_SPACE";
        if(target is null||!DroneSystem.InSpace(target))return "TARGET_UNAVAILABLE";
        if(source.CapacitorRecharge is null&&!NativeFighterNeutralization.Capacitorless(world.NativeFighters.GetValueOrDefault(source.Id),source,p)||target.CapacitorRecharge is null)return "CAPACITOR_DEFINITION_REQUIRED";
        if(p.Operation=="inject")return target.Id==source.Id?null:"SELF_TARGET_REQUIRED";
        if(target.Id==source.Id)return "REMOTE_TARGET_REQUIRED";
        if(p.Operation=="transmit"&&!EffectSystem.Query(world,target.Id).RemoteAssistance.Allowed)return "ASSISTANCE_BLOCKED";
        if(EffectSystem.LockFailure(world,source,target) is string f)return f;
        if(!source.Locks.TryGetValue(target.Id,out var at)||at>world.TimeUs)return "TARGET_NOT_LOCKED";
        var distance=(target.Position-source.Position).Length();
        return p.FalloffMeters is double falloff?!EnergyRange.InRange(distance,range,falloff)?"OUT_OF_RANGE":null:distance>range?"OUT_OF_RANGE":null;
    }
    public static EnergyOutcome Resolve(WorldState world,EnergyRequest request)
    {
        ValidatePayload(request.Payload);
        var source=world.Ships.Single(s=>s.Id==request.SourceId);var target=world.Ships.Single(s=>s.Id==request.TargetId);
        if(!DroneSystem.InSpace(source)||!DroneSystem.InSpace(target)||source.CapacitorRecharge is null&&!NativeFighterNeutralization.Capacitorless(world.NativeFighters.GetValueOrDefault(source.Id),source,request.Payload)||target.CapacitorRecharge is null
            ||(request.Payload.Operation=="inject")!=(source.Id==target.Id))
            throw new EngineException("ENERGY_TARGET","Alive actors with explicit capacitor definitions and valid self/remote targeting required.");
        var p=request.Payload;var sb=source.Capacitor;var tb=target.Capacitor;
        var hostile=p.Operation is "neutralize" or "nosferatu";
        var receiver=p.Operation!="inject"?EffectSystem.Query(world,target.Id):null;
        var multiplier=hostile?receiver!.EnergyWarfareMultiplier:1;EnergyWarfare.Validate(multiplier);
        var assistance=p.Operation=="transmit"?receiver!.RemoteAssistance:null;
        var sourceCapacity=source.CapacitorRecharge?.Capacity??0;var targetCapacity=target.CapacitorRecharge.Capacity;
        if((p.FalloffMeters is not null)!=(request.OptimalMeters is not null))throw new EngineException("ENERGY_RANGE_INPUT","Explicit sampled optimal required only for ranged energy requests.");
        var inputs=new EnergyInputs(world.TimeUs,sourceCapacity,targetCapacity,sb,tb){SourceResourcePolicy=source.CapacitorRecharge is null?"unused_native_fighter_neutralizer":"modeled_capacitor",Range=p.FalloffMeters is double falloff?
            new(source.Position,target.Position,request.OptimalMeters!.Value,falloff):null};
        var limits=EvaluateLimits(p,inputs,multiplier,assistance);var amount=limits.Applied;
        double generated=0,destroyed=0;
        switch(p.Operation)
        {
            case "neutralize":
                destroyed=amount;ResourceSystem.SetCapacitor(target,tb-amount,world.TimeUs);break;
            case "nosferatu":
                ResourceSystem.SetCapacitor(target,tb-amount,world.TimeUs);ResourceSystem.SetCapacitor(source,Math.Min(sourceCapacity,sb+amount),world.TimeUs);break;
            case "transmit":
            case "inject":
                generated=amount;ResourceSystem.SetCapacitor(target,Math.Min(targetCapacity,tb+amount),world.TimeUs);break;
        }
        return new(source.Id,target.Id,request.AbilityId,request.CauseId,p.Operation,p.Condition,p.Amount,amount,limits.AvailableRequest-amount,
            sb,source.Capacitor,tb,target.Capacitor,generated,destroyed,limits.Reason){Inputs=inputs,FalloffMeters=p.FalloffMeters,ReceiverBonus=limits.ReceiverBonus,
            Assistance=assistance is null?null:new(assistance.Allowed,assistance.Multiplier,receiver!.Attributes["target/remoteRepairReceived"],receiver.NativeGraphTraces?.GetValueOrDefault("ship/2116"),
                WorldReceiverEffects(world,target.Id)),Warfare=!hostile?null:
                new(multiplier,limits.AfterResistance,limits.Resisted,limits.ConditionRejected,limits.ResourceLimited,receiver!.Attributes["target/energyWarfareReceived"],
                    receiver.NativeGraphTraces?.GetValueOrDefault("ship/2045"),receiver.Contributions.Where(e=>e.Channel==EffectChannel.EnergyWarfareReceived).Select(e=>e.EffectId).ToArray()){RangeRejected=limits.RangeRejected}};
    }
    private static string[] WorldReceiverEffects(WorldState world,string targetId)=>world.Effects.Where(e=>e.TargetId==targetId&&e.Status=="active"&&RemoteRepairReceiverSystem.Eligible(e)).OrderBy(e=>e.Id,StringComparer.Ordinal).Select(e=>e.Id).ToArray();
}
