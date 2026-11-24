using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>A fixed world-space point in metres with a delay from the authored command time.</summary>
public readonly record struct DelayedRadialPulseRequest(Vec3 Center, long DelayUs, double RadiusMetres,
    double ThermalDamage)
{
    public bool IsValid() => DelayUs > 0 && DisplacementRequest.Finite(Center)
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
        // Keep the existing single-pulse event digest for recorded replays.
        var commandSeq = definition.DelayedPulses.Length > 1 ? item.Data.OrderKey : -1;
        ResolvePulse(context, defense, item.Data.Entity, EntityId.None, pulse.Center,
            pulse.RadiusMetres, pulse.ThermalDamage, commandSeq);
    }
}
