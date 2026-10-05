using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class BastionRuntime
{
    // Validates durable command/execution provenance, not capacitor ledger authenticity.
    public static void ValidateOrigins(WorldState world){
        ValidateCauses(world);
        ScriptExecutions.Validate(world);
        ModePayments.Validate(world);
        void Need(bool ok){if(!ok)throw new EngineException("BASTION_COMMAND_HISTORY","Bastion cycle disagrees with retained command or execution origin.");}
        foreach(var ship in world.Ships)foreach(var ability in ship.Abilities.Where(a=>a.Bastion is not null)){
            var cycles=world.BastionCycles.Where(c=>c.SourceId==ship.Id&&c.AbilityId==ability.Id).ToArray();
            Need(cycles.LongLength==ability.Activations&&cycles.All(c=>c.Settings==ability.Bastion));
            Need(world.ModeResourceAccounts.TryGetValue(ship.Id,out var account));
            Need(account!.Payments.Count(p=>p.AbilityId==ability.Id)==cycles.Length);
            foreach(var cycle in cycles){
                var payment=account.Payments.SingleOrDefault(p=>p.ActivationSequence==cycle.ActivationSequence);
                Need(payment is not null&&payment.AbilityId==cycle.AbilityId&&payment.TimeUs==cycle.StartedAtUs&&payment.OriginalReceiptSequence==cycle.OriginalReceiptSequence
                    &&payment.Cost==new ModeResourceCost(ScriptNumber.Known(cycle.Settings.ActivationCostGJ),null,0,ModeResources.ExactFuel));
            }
        }
        foreach(var cycle in world.BastionCycles){
            var ship=world.Ships.SingleOrDefault(s=>s.Id==cycle.SourceId);
            Need(ship is not null&&ship.Abilities.Any(a=>a.Id==cycle.AbilityId&&a.Bastion==cycle.Settings));
            Need(world.ScriptExecutionOrigins.TryGetValue(cycle.ActivationSequence,out var origin));
            Need(origin is not null&&origin.EntityId==cycle.SourceId&&origin.AbilityId==cycle.AbilityId&&origin.Team==ship!.Team&&origin.TimeUs==cycle.StartedAtUs&&origin.CommandId is not null);
            var command=world.ScriptCommandOutcomes.GetValueOrDefault(CommandIdentity.Key(origin!.Team,origin.CommandId!));
            Need(command is not null&&command.Receipt.EventSequence==cycle.OriginalReceiptSequence&&command.Receipt.TimeUs<=cycle.StartedAtUs);
            var stops=world.ScriptCommandOutcomes.Values.Where(o=>o.Team==ship!.Team&&o.Receipt.Status==ScriptFeedbackStatus.accepted
                &&o.Receipt.Submission is {Kind:"DeactivateAbility"}&&o.Receipt.EntityId==cycle.SourceId&&o.Receipt.AbilityId==cycle.AbilityId
                &&o.Receipt.EventSequence>cycle.ActivationSequence&&o.Receipt.EventSequence<(cycle.EndSequence??checked(world.EventSequence+1)))
                .OrderBy(o=>o.Receipt.EventSequence).ToArray();
            var stop=stops.FirstOrDefault()?.Receipt;
            Need(cycle.StopReceiptSequence==stop?.EventSequence&&cycle.StopRequestedAtUs==stop?.TimeUs);
        }
    }
    public sealed record TerminationCause(string Reason,long TimeUs,long Sequence);
    public static TerminationCause? CauseAt(WorldState world,BastionCycleState cycle,long sequence)=>CauseAt(world,BastionCycle.ToMode(cycle),sequence);
    public static TerminationCause? CauseAt(WorldState world,ModeCycleState cycle,long sequence){
        var causes=new List<TerminationCause>();
        void Add(string reason,long time,long cause){
            if(cause>cycle.ActivationSequence&&cause<sequence&&time>=cycle.StartedAtUs&&time<=world.TimeUs)
                causes.Add(new(reason,time,cause));
        }
        foreach(var d in world.ShipDestructions.Where(d=>d.ShipId==cycle.SourceId))Add("SOURCE_DESTROYED",d.TimeUs,d.Sequence);
        foreach(var t in world.SpatialTrips.Where(t=>t.Plan.ShipId==cycle.SourceId&&t.DepartureSequence is not null))Add("SOURCE_NOT_IN_SPACE",t.Plan.DepartAtUs,t.DepartureSequence!.Value);
        foreach(var b in world.ModuleBurnouts.Where(b=>b.ShipId==cycle.SourceId&&b.ModuleId==cycle.AbilityId))Add("MODULE_BURNED_OUT",b.TimeUs,b.Sequence);
        return causes.OrderBy(c=>c.TimeUs).ThenBy(c=>c.Sequence).FirstOrDefault();
    }
    // Cross-check cycle causes against physical world records. This is one recovery gate,
    // not authentication of the underlying physical records or the payment ledger.
    public static void ValidateCauses(WorldState world){
        BastionHistory.Validate(world.BastionCycles,world.TimeUs,world.EventSequence);
        foreach(var cycle in world.BastionCycles){
            var cause=CauseAt(world,cycle,cycle.EndSequence??checked(world.EventSequence+1));
            if(cause is null){
                if(cycle.CauseSequence is not null||cycle.Reason is "SOURCE_DESTROYED" or "MODULE_BURNED_OUT" or "SOURCE_NOT_IN_SPACE" or "MODULE_OFFLINE")
                    throw new EngineException("BASTION_CAUSAL_HISTORY","Terminal cause has no corresponding physical event.");
            }else if(cycle.Status!="ended"||cycle.Reason!=cause.Reason||cycle.CauseSequence!=cause.Sequence||cycle.EndedAtUs!=cause.TimeUs)
                throw new EngineException("BASTION_CAUSAL_HISTORY","Bastion did not terminate at its earliest recorded physical cause.");
        }
    }
    public static void ValidateDefinition(NativeMotionBinding? native,ShipState ship)
    {
        var abilities=ship.Abilities.Where(a=>a.Bastion is not null||a.Mechanism=="bastion").ToArray();
        if(abilities.Length==0&&native?.Bastions.Count is null or 0)return;
        if(native is null||native.Bastions.Count!=1||abilities.Length!=1||ship.Fighter is not null||ship.Drone is not null)
            throw new EngineException("BASTION_NATIVE_BINDING","Development Bastion requires one source-bound ordinary ship module.");
        var a=abilities.Single();
        if(a.Bastion is not {} settings||a.Mechanism!="bastion"||!native.Bastions.TryGetValue(a.Id,out var input))
            throw new EngineException("BASTION_NATIVE_BINDING","Dedicated ability and matching native source required.");
        BastionCycle.ValidateSettings(settings);
        if(input.ModuleId!=a.Id||input.Source!=native.Snapshot.Source||!input.DisallowEarlyDeactivation
            ||Wire.Hash(input.Inactive)!=Wire.Hash(native.Snapshot)||settings.DurationUs!=input.DurationUs
            ||settings.AutoRepeat==input.DisallowAutoRepeat||settings.SourcedCost!=input.CapacitorCostGJ
            ||a.CycleUs!=settings.DurationUs||a.CapacitorCost!=settings.ActivationCostGJ||a.AmmoPerActivation!=0||a.Effects.Count!=0
            ||a.Repair is not null||a.Energy is not null||a.ShipJump is not null||native.ActivationCosts.ContainsKey(a.Id))
            throw new EngineException("BASTION_NATIVE_BINDING","Ability, experimental payment and native source graph differ.");
        _=input.Active.EvaluateBase(input.Source);
    }
}
