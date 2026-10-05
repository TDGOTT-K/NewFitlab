namespace NEngine.Core;

public sealed record ModePaymentAccountingReport(string Version,long EndTimeUs,long EndEventSequence,int PaymentsChecked,
    string InitialStateHash,string FinalStateHash,CapacitorAccountingReport Capacitor,
    string Scope="scenario_and_complete_event_log_reconciliation_not_authenticated_world_recovery");

/// <summary>Joins the authoritative capacitor replay to closed fuel payments; no second recharge formula.</summary>
public static class ModePaymentAccounting
{
    public const string Version="mode-payment-capacitor-reconciliation-v1";
    public static ModePaymentAccountingReport Analyze(WorldState initial,WorldState final,IReadOnlyList<CombatEvent> events){
        ModePayments.Validate(final,initial);
        var report=CapacitorAccounting.Analyze(CapacitorAccounting.Capture(initial),CapacitorAccounting.Capture(final),events);
        var registered=initial.Ships.SelectMany(s=>s.Abilities.Where(CycleModeRuntime.IsMode).Select(a=>(Ship:s.Id,Ability:a.Id))).ToHashSet();
        var activations=events.Where(e=>e.Kind=="Activated"&&e.SourceId is not null&&e.EntityId is not null&&registered.Contains((e.SourceId,e.EntityId))).ToDictionary(e=>e.Sequence);
        var payments=final.ModeResourceAccounts.Values.SelectMany(a=>a.Payments).ToArray();
        void Need(bool ok){if(!ok)throw new EngineException("MODE_CAPACITOR_HISTORY","Mode payment differs from scenario-rooted complete capacitor event replay.");}
        Need(payments.Length==activations.Count);
        var rows=report.Changes.Where(c=>c.Kind=="activation").ToDictionary(c=>c.Sequence);
        foreach(var p in payments){
            Need(activations.TryGetValue(p.ActivationSequence,out var activation)&&rows.TryGetValue(p.ActivationSequence,out _));
            var row=rows[p.ActivationSequence];
            Need(activation!.SourceId==p.SourceId&&activation.EntityId==p.AbilityId&&activation.TimeUs==p.TimeUs
                &&row.EntityId==p.SourceId&&row.TimeUs==p.TimeUs&&row.ActivationCost==p.Cost.CapacitorGJ.Value
                &&row.Before==p.Resources.CapacitorBefore&&row.After==p.Resources.CapacitorAfter);
        }
        return new(Version,final.TimeUs,final.EventSequence,payments.Length,Wire.Hash(initial),Wire.Hash(final),report);
    }
}
