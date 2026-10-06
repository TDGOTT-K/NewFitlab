namespace NEngine.Core;

public sealed record ModePayment(long ActivationSequence,long OriginalReceiptSequence,long TimeUs,string SourceId,string AbilityId,
    ModeResourceCost Cost,ModeResourcePayment Resources);
public sealed record ModeResourceAccount
{
    public Dictionary<int,long> OpeningFuel { get; init; }=[];
    public Dictionary<int,long> Fuel { get; init; }=[];
    public List<ModePayment> Payments { get; init; }=[];
}

/// <summary>Durable closed fuel pool and paid-cycle ledger. No cargo transfers, refunds or checkpoint admission.</summary>
public static class ModePayments
{
    public const string RuleVersion="closed-mode-resource-ledger-v3";
    public static ModeResourceAccount Create(IReadOnlyDictionary<int,long> opening){
        Need(opening is not null&&opening.Count<=4096&&opening.All(p=>p.Key>0&&p.Value is >=0 and <=1_000_000_000));
        return new(){OpeningFuel=new(opening!),Fuel=new(opening!)};
    }
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("MODE_PAYMENT_HISTORY","Mode payment identity, cost or closed fuel balance is inconsistent.");}
    static void Command(ScriptCommandOutcome outcome,string team,string entity,string ability,string command,long? submission,long activation,long time){
        Need(outcome is not null&&outcome.Team==team&&outcome.Receipt is not null);
        var receipt=outcome.Receipt;
        Need(receipt.Kind==ScriptFeedbackKind.command&&receipt.Status==ScriptFeedbackStatus.accepted
            &&receipt.EventSequence>0&&receipt.EventSequence<activation&&receipt.TimeUs>=0&&receipt.TimeUs<=time
            &&receipt.EntityId==entity&&receipt.AbilityId==ability&&submission is >0
            &&receipt.Submission is {Kind:"ActivateAbility"} body&&body.Id==submission&&body.CommandId==command
            &&body.EntityId==entity&&body.AbilityId==ability);
    }
    public static string? TryPay(WorldState world,ShipState ship,AbilityState ability,ModeResourceCost cost){
        Need(world.Ships.Any(s=>ReferenceEquals(s,ship))&&ship.Abilities.Any(a=>ReferenceEquals(a,ability))&&world.ModeResourceAccounts.ContainsKey(ship.Id));
        Need(CycleModeRuntime.IsMode(ability)&&cost==CycleModeRuntime.Cost(ability));
        var account=world.ModeResourceAccounts[ship.Id];
        var command=world.ScriptActivationOrigins.GetValueOrDefault(CommandIdentity.Key(ship.Id,ability.Id));
        Need(command is not null&&world.ScriptCommandOutcomes.ContainsKey(CommandIdentity.Key(command.Team,command.CommandId)));
        var outcome=world.ScriptCommandOutcomes[CommandIdentity.Key(command!.Team,command.CommandId)];
        var receipt=outcome.Receipt;
        var sequence=checked(world.EventSequence+1);
        Need(command.Team==ship.Team&&command.EntityId==ship.Id&&command.AbilityId==ability.Id
            &&account.Payments.All(p=>p.ActivationSequence<sequence&&p.TimeUs<=world.TimeUs));
        Command(outcome,ship.Team,ship.Id,ability.Id,command.CommandId,command.SubmissionId,sequence,world.TimeUs);
        var failure=BattleFuelAccounts.TryPay(world,ship,ability,cost,account.Fuel,out var resources);
        if(failure is not null)return failure;
        // Caller emits Activated next, without intervening events. The identity is checked by Validate.
        account.Payments.Add(new(sequence,receipt.EventSequence,world.TimeUs,ship.Id,ability.Id,cost,resources!));
        return null;
    }
    // The initial world must be reconstructed from the declared scenario, not from saved balances.
    // This anchors closed fuel and registered costs; it does not replay all capacitor users/recharge.
    public static void Validate(WorldState world,WorldState initial){
        void Origin([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("MODE_RESOURCE_ORIGIN","Mode account, opening fuel or registered payment settings differ from the initial scenario.");}
        Origin(initial.TimeUs==0&&initial.ModeResourceAccounts is not null&&world.ModeResourceAccounts is not null);
        var definitions=initial.Ships.Where(s=>s.Abilities.Any(CycleModeRuntime.IsMode)).ToDictionary(s=>s.Id,StringComparer.Ordinal);
        Origin(definitions.Keys.Order(StringComparer.Ordinal).SequenceEqual(initial.ModeResourceAccounts!.Keys.Order(StringComparer.Ordinal))
            &&definitions.Keys.Order(StringComparer.Ordinal).SequenceEqual(world.ModeResourceAccounts!.Keys.Order(StringComparer.Ordinal))
            &&definitions.Keys.Order(StringComparer.Ordinal).SequenceEqual(world.Ships.Where(s=>s.Abilities.Any(CycleModeRuntime.IsMode)).Select(s=>s.Id).Order(StringComparer.Ordinal)));
        foreach(var (id,definition) in definitions){
            var candidates=world.Ships.Where(s=>s.Id==id).ToArray();Origin(candidates.Length==1);var ship=candidates[0];
            var expected=initial.ModeResourceAccounts![id];var account=world.ModeResourceAccounts![id];
            Origin(account is not null&&account.OpeningFuel is not null&&account.Payments is not null&&expected.Payments.Count==0&&ship.Team==definition.Team
                &&Wire.Hash(account.OpeningFuel)==Wire.Hash(expected.OpeningFuel));
            var modes=definition.Abilities.Where(CycleModeRuntime.IsMode).ToDictionary(a=>a.Id,StringComparer.Ordinal);
            Origin(modes.Keys.Order(StringComparer.Ordinal).SequenceEqual(ship.Abilities.Where(CycleModeRuntime.IsMode).Select(a=>a.Id).Order(StringComparer.Ordinal)));
            foreach(var (abilityId,original) in modes){
                var selected=ship.Abilities.Where(a=>a.Id==abilityId).ToArray();Origin(selected.Length==1);var a=selected[0];
                Origin(a.Mechanism==original.Mechanism&&a.Bastion==original.Bastion&&a.CycleMode==original.CycleMode
                    &&a.CycleUs==original.CycleUs&&a.CapacitorCost==original.CapacitorCost);
            }
            Origin(account!.Payments.All(p=>p is not null&&modes.TryGetValue(p.AbilityId,out var a)&&p.Cost==CycleModeRuntime.Cost(a)));
        }
        Validate(world);
    }
    public static void Validate(WorldState world){
        var identities=new HashSet<long>();
        foreach(var (id,account) in world.ModeResourceAccounts){
            var ship=world.Ships.SingleOrDefault(s=>s.Id==id);Need(ship is not null&&account is not null);
            var remaining=Create(account!.OpeningFuel).Fuel;long previous=0;long previousTime=0;
            foreach(var p in account.Payments){
                Need(p is not null&&p.Resources is not null&&p.Cost is not null&&p.SourceId==id&&ship!.Abilities.Any(a=>a.Id==p.AbilityId)
                    &&p.ActivationSequence>previous&&p.ActivationSequence<=world.EventSequence&&p.TimeUs>=previousTime&&p.TimeUs<=world.TimeUs&&identities.Add(p.ActivationSequence));
                var payment=p!;previous=payment.ActivationSequence;previousTime=payment.TimeUs;
                Need(world.ScriptExecutionOrigins.TryGetValue(payment.ActivationSequence,out var origin)&&origin is not null
                    &&origin.ActivationSequence==payment.ActivationSequence&&origin.EntityId==id&&origin.AbilityId==payment.AbilityId&&origin.TimeUs==payment.TimeUs&&origin.Team==ship!.Team&&origin.CommandId is not null);
                var command=world.ScriptCommandOutcomes.GetValueOrDefault(CommandIdentity.Key(origin!.Team,origin.CommandId!));
                Need(command is not null&&command.Receipt.EventSequence==payment.OriginalReceiptSequence);
                Command(command,ship!.Team,id,payment.AbilityId,origin.CommandId!,origin.SubmissionId,payment.ActivationSequence,payment.TimeUs);
                // Replay only this transaction's resource arithmetic and closed fuel pool.
                // Other capacitor users/recharge prevent treating this as full capacitor-history authentication.
                var probe=new ShipState{Id=id,Team=ship!.Team,Position=Vec3.Zero,Velocity=Vec3.Zero,Capacitor=payment.Resources.CapacitorBefore};
                if(BattleFuelAccounts.Shared(world,id))Need(BattleFuelAccounts.HistoryStock(world,id,payment.AbilityId,payment.ActivationSequence,payment.Resources,payment.Cost.FuelTypeId??0,[])==payment.Resources.FuelBefore);
                else Need(ModeResources.TryPay(probe,remaining,payment.Cost,payment.TimeUs,out var expected) is null&&expected==payment.Resources);
            }
            Need(account.Fuel.Count==remaining.Count&&remaining.All(p=>account.Fuel.TryGetValue(p.Key,out var actual)&&actual==p.Value));
        }
    }
}
