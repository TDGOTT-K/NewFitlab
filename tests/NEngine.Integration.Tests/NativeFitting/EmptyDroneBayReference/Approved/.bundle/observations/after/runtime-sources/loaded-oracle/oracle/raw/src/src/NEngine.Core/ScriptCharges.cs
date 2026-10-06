namespace NEngine.Core;

public sealed record ScriptChargeChoice(string Key,int TypeId,int CapacityRounds,long ExchangeDurationUs,int AvailableRounds);
public sealed record ScriptChargeConfiguration(ScriptSupport Support,string ReasonCode,string? SelectedKey,string? PendingLifecycleId,
    long? StartedAtUs,long? DueAtUs,IReadOnlyList<ScriptChargeChoice> Choices);
public sealed record ScriptChargeExchangeDetails(string FromKey,string ToKey,int LoadedBeforeRounds,int ReservedDestinationRounds);

/// <summary>Registered native ordinary ammunition only; keys are opaque shared cargo-pool identities.</summary>
public static class ScriptCharges
{
    public static ScriptChargeConfiguration Describe(ShipState ship,AbilityState ability,Observation observation){
        var choices=observation.ChargeOptions.Where(c=>c.ShipId==ship.Id&&c.AbilityId==ability.Id).Select(c=>
            new ScriptChargeChoice(c.Key,c.TypeId,c.MagazineCharges,c.ReloadUs,ship.AmmoCargo[c.Key])).ToArray();
        var pending=observation.PendingChargeChanges.SingleOrDefault(c=>c.ShipId==ship.Id&&c.AbilityId==ability.Id);
        return choices.Length==0?new(ScriptSupport.unsupported,"NO_REGISTERED_CHARGE_EXCHANGE",null,null,null,null,[]):
            new(ScriptSupport.supported,"REGISTERED_ORDINARY_CHARGE_EXCHANGE",ability.ReloadSettings!.CargoKey,pending?.Id,pending?.StartedAtUs,pending?.DueAtUs,choices);
    }
    public static ScriptLifecycleRecord Record(ChargeChange c,long sequence,long eventSequence,long time,ScriptLifecyclePhase phase){
        var metric=phase==ScriptLifecyclePhase.started?"reservedRounds":phase==ScriptLifecyclePhase.completed?"loadedRounds":null;
        return new(sequence,time,eventSequence,c.Id,"charge_exchange",phase,c.ShipId,c.AbilityId,null,
            new("command",c.StartedAtUs,c.StartSequence,c.Submission!.Id,c.Submission.CommandId),null,
            phase==ScriptLifecyclePhase.ended?c.ReasonCode:null,metric,metric is null?null:"rounds",
            metric is null?new(ScriptValueState.notApplicable,null,"CANCELLED_NOT_LOADED"):ScriptNumber.Known(c.Reserved)){
                ChargeExchange=new(c.FromKey,c.ToKey,c.OldLoaded,c.Reserved)};
    }
}
