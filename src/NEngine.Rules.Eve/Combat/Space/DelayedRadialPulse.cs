using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

public enum PulseDamageChannel
{
    Thermal = 0,
    Em,
    Explosive,
    Kinetic,
}

/// <summary>A fixed world-space point in metres with a delay from the authored command time.</summary>
/// <param name="Center">Fixed world-space center in metres.</param>
/// <param name="DelayUs">Delay from the authored command time in microseconds.</param>
/// <param name="RadiusMetres">Inclusive radius around the center in metres.</param>
/// <param name="ThermalDamage">Raw hitpoints in the selected channel, using the original payload field name.</param>
public readonly record struct DelayedRadialPulseRequest(Vec3 Center, long DelayUs, double RadiusMetres,
    double ThermalDamage)
{
    public PulseDamageChannel DamageChannel { get; init; }

    /// <summary>Include the due-time evaluation in combat replay, even when it hits nothing.</summary>
    public bool ReportResolution { get; init; }

    public bool IsValid() => DelayUs > 0 && DisplacementRequest.Finite(Center)
        && DamageChannel is >= PulseDamageChannel.Thermal and <= PulseDamageChannel.Kinetic
        && new RadialPulseRequest(RadiusMetres, ThermalDamage).IsValid();
}

public static class DelayedRadialPulse
{
    internal const int StartCode = 14;
    internal const int DueCode = 15;

    public static EventSeed Start(long timeUs, long orderKey, EntityId ship, int pulseIndex) =>
        new(timeUs, EvePhases.Id(EvePhase.PreDecisionReload), orderKey, EveModules.Id(EveModule.Space),
            StartCode, ship, pulseIndex, -1);
}

internal sealed partial class SpaceModule
{
    private void StartDelayedPulse(in ScheduledEvent item, ModuleContext context)
    {
        var author = item.Data.Entity;
        var inSpace = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).InSpace(author);
        ProjectionFacts.Command(definition, context, item, author, EntityId.None, EntityId.None,
            inSpace, inSpace ? EveReason.None : EveReason.EntityNotInSpace);
        if (!inSpace) return;

        var pulse = definition.DelayedPulses[(int)item.Data.Token];
        var due = checked(context.TimeUs + pulse.DelayUs);
        // Motion commits, displacement and warp arrivals all precede sampling at the due time.
        context.Schedule(new(due, EvePhases.Id(EvePhase.PreDecisionReload), item.Data.OrderKey, context.Id,
            DelayedRadialPulse.DueCode, author, item.Data.Token, 0));
    }

    private void ResolveDelayedPulse(in ScheduledEvent item, ModuleContext context)
    {
        var pulse = definition.DelayedPulses[(int)item.Data.Token];
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var author = item.Data.Entity;
        // Keep the existing single-pulse event digest for recorded replays.
        var commandSeq = definition.DelayedPulses.Length > 1 ? item.Data.OrderKey : -1;
        ResolvePulse(context, defense, author, EntityId.None, pulse.Center,
            pulse.RadiusMetres, pulse.ThermalDamage, pulse.DamageChannel, commandSeq);
        if (definition.ReplayProjection && pulse.ReportResolution)
        {
            var resolution = context.Emit((int)ProjectionFact.RadialPulseResolved, author, EntityId.None,
                EntityId.None, 0);
            // Even a single pulse's resolution carries the original command sequence.
            ProjectionFacts.CommandIdentity(context, author, EntityId.None, EntityId.None,
                resolution, item.Data.OrderKey);
        }
    }
}
