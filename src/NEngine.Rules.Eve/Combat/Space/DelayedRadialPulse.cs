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

    public static EventSeed Start(long timeUs, long orderKey, EntityId ship) =>
        new(timeUs, EvePhases.Id(EvePhase.PreDecisionReload), orderKey, EveModules.Id(EveModule.Space),
            StartCode, ship, 0, -1);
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

        var due = checked(context.TimeUs + definition.DelayedPulse!.Value.DelayUs);
        // Motion commits, displacement and warp arrivals all precede sampling at the due time.
        context.Schedule(new(due, EvePhases.Id(EvePhase.PreDecisionReload), item.Data.OrderKey, context.Id,
            DelayedRadialPulse.DueCode, author, 0, 0));
    }

    private void ResolveDelayedPulse(in ScheduledEvent item, ModuleContext context)
    {
        var pulse = definition.DelayedPulse!.Value;
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        ResolvePulse(context, defense, item.Data.Entity, EntityId.None, pulse.Center,
            pulse.RadiusMetres, pulse.ThermalDamage);
    }
}
