using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record ScriptModeCycle(long ActivationSequence,long OriginalReceiptSequence,long? OriginSubmissionId,string? OriginCommandId,
    long StartedAtUs,long DueAtUs,string Status,long? StopRequestedAtUs,long? StopReceiptSequence,long? StopSubmissionId,string? StopCommandId,
    long? EndedAtUs,long? EndSequence,string? ReasonCode,ScriptNumber PaidCapacitorGJ,ScriptNumber PaidFuelUnits);
public sealed record ScriptCycleMode(ScriptSupport Support,string ReasonCode,int? SourceEffectId,string? CycleRuleVersion,
    string? ResourceRuleVersion,string? FuelPolicy,long? DurationUs,bool? AutoRepeat,string? StopPolicy,
    ScriptNumber SourcedCapacitorCostGJ,ScriptNumber EffectiveCapacitorCostGJ,int? FuelTypeId,ScriptNumber FuelCostUnits,
    ScriptNumber AvailableFuelUnits,ScriptFeatureState MicroJumpRestriction,ScriptModeCycle? CurrentCycle,ScriptModeCycle? LatestCycle);
public sealed record CycleModeView(string EntityId,string AbilityId,ScriptCycleMode Mode);

/// <summary>Own-team allowlist. No source graph, foreign cause identity or complete payment history is exposed.</summary>
public static class ScriptCycleModes
{
    static ScriptNumber Unknown(string reason)=>new(ScriptValueState.unknown,null,reason);
    static ScriptNumber None()=>new(ScriptValueState.notApplicable,null,"NO_MODE_FUEL");
    public static ScriptCycleMode Missing(bool registered)=>new(registered?ScriptSupport.unknown:ScriptSupport.unsupported,
        registered?"MODE_NOT_OBSERVED":"NO_REGISTERED_PAID_MODE",null,null,null,null,null,null,null,
        Unknown("MODE_SOURCE_NOT_OBSERVED"),Unknown("MODE_COST_NOT_OBSERVED"),null,registered?Unknown("MODE_COST_NOT_OBSERVED"):None(),
        registered?Unknown("MODE_INVENTORY_NOT_OBSERVED"):None(),new(ScriptSupport.unknown,"ACTION_RULE_NOT_OBSERVED"),null,null);
    public static ScriptCycleMode Describe(ShipState ship,AbilityState ability,Observation observation)=>
        observation.CycleModes.SingleOrDefault(v=>v.EntityId==ship.Id&&v.AbilityId==ability.Id) is {} view?Wire.Clone(view.Mode):Missing(CycleModeRuntime.IsMode(ability));
    public static IReadOnlyList<CycleModeView> Observe(WorldState world,string team){
        var result=new List<CycleModeView>();
        foreach(var ship in world.Ships.Where(s=>s.Team==team))foreach(var ability in ship.Abilities.Where(CycleModeRuntime.IsMode)){
            var native=world.FittingGraphs.GetValueOrDefault(ship.Id);var input=native?.CycleModes.GetValueOrDefault(ability.Id);
            var bastion=native?.Bastions.GetValueOrDefault(ability.Id);var effect=input?.EffectId??(bastion is null?(int?)null:EveBastionInputs.EffectId);
            var cost=CycleModeRuntime.Cost(ability);var settings=CycleModeRuntime.Settings(ability);
            var account=world.ModeResourceAccounts.GetValueOrDefault(ship.Id);
            var cycles=CycleModeRuntime.All(world).Where(c=>c.SourceId==ship.Id&&c.AbilityId==ability.Id).ToArray();
            var action=CycleModeActions.Rules.Any(r=>r.EffectId==effect&&r.Action=="shipMicroJump")
                ?new ScriptFeatureState(ScriptSupport.supported,CycleModeActions.RuleVersion):new(ScriptSupport.unknown,"NO_REVIEWED_MODE_MICROJUMP_RULE");
            result.Add(new(ship.Id,ability.Id,new(ScriptSupport.supported,"REGISTERED_PAID_MODE_EXPERIMENT",effect,ModeCycle.RuleVersion,ModeResources.RuleVersion,
                cost.FuelPolicy,settings.DurationUs,settings.AutoRepeat,"stop_renewal_at_paid_boundary",input?.CapacitorCostGJ??bastion?.CapacitorCostGJ??Unknown("MODE_SOURCE_NOT_OBSERVED"),
                cost.CapacitorGJ with{},cost.FuelTypeId,cost.FuelTypeId is null?None():ScriptNumber.Known(cost.SourcedFuelQuantity),
                cost.FuelTypeId is not int fuel?None():account is null?Unknown("MODE_INVENTORY_NOT_OBSERVED"):ScriptNumber.Known(BattleFuelAccounts.Balance(world,ship.Id,ability.Id,account.Fuel).GetValueOrDefault(fuel)),
                action,Cycle(world,cycles.SingleOrDefault(c=>c.Status=="active")),Cycle(world,cycles.LastOrDefault()))));
        }
        return result;
    }
    public static ScriptModeCycle? Cycle(WorldState world,ModeCycleState? c){
        if(c is null)return null;
        var team=world.Ships.Single(s=>s.Id==c.SourceId).Team;
        var origin=world.ScriptExecutionOrigins.GetValueOrDefault(c.ActivationSequence);
        var stops=c.StopReceiptSequence is {} receipt?world.ScriptCommandOutcomes.Values.Where(o=>o.Team==team&&o.Receipt.EventSequence==receipt).ToArray():[];
        if(stops.Length>1)throw new EngineException("MODE_COMMAND_HISTORY","Mode stop receipt identity is not unique.");
        var stop=stops.SingleOrDefault()?.Receipt.Submission;
        var payments=world.ModeResourceAccounts.GetValueOrDefault(c.SourceId)?.Payments.Where(p=>p.ActivationSequence==c.ActivationSequence).ToArray()??[];
        if(payments.Length>1)throw new EngineException("MODE_PAYMENT_HISTORY","Mode payment identity is not unique.");
        var payment=payments.SingleOrDefault();var paid=payment?.Resources;
        return new(c.ActivationSequence,c.OriginalReceiptSequence,origin?.SubmissionId,origin?.CommandId,c.StartedAtUs,c.DueAtUs,c.Status,
            c.StopRequestedAtUs,c.StopReceiptSequence,stop?.Id,stop?.CommandId,c.EndedAtUs,c.EndSequence,c.Reason,
            payment is null?Unknown("MODE_PAYMENT_NOT_OBSERVED"):payment.Cost.CapacitorGJ with{},
            payment is null?Unknown("MODE_PAYMENT_NOT_OBSERVED"):payment.Cost.FuelTypeId is null?None():ScriptNumber.Known(paid!.ChargedFuelUnits));
    }
}
