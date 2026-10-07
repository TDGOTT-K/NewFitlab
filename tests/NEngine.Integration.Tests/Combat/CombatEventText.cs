using System.Globalization;
using NEngine.Integration.Tests.Combat.Capture;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Integration.Tests.Combat;

/// <summary>
/// Renders new-engine events in the frozen engine's external form (cold path, tests and hosts only).
/// Frozen conventions: sequences are 1-based decimal text; repair events name their entity
/// "repair-&lt;activation sequence&gt;"; ActivationFailed carries no amount.
/// </summary>
internal static class CombatEventText
{
    internal static CapturedEvent Of(in DomainEvent e, CombatDefinition definition)
    {
        var kind = (EveEvent)e.Code;
        var cause = e.CauseSequence < 0 ? null : Text(e.CauseSequence);
        var entity = kind is EveEvent.RepairScheduled or EveEvent.RepairApplied or EveEvent.RepairCancelled
            ? "repair-" + cause : Name(e.Subject, definition);
        long? amount = kind == EveEvent.ActivationFailed ? null : BitConverter.DoubleToInt64Bits(e.Value);
        return new(e.TimeUs, kind.ToString(), Name(e.Source, definition), Name(e.Target, definition), entity,
            amount, EveReasonText.Of((EveReason)e.Reason), cause);
    }

    private static string Text(long journalSequence) =>
        EveSequence.External(journalSequence).ToString(CultureInfo.InvariantCulture);

    private static string? Name(EntityId entity, CombatDefinition definition) =>
        entity == EntityId.None ? null : definition.Name(entity);
}
