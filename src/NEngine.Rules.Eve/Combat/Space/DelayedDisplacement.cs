using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>A scenario-authored relative offset in metres and a delay from the command time.</summary>
public readonly record struct DisplacementRequest(Vec3 Offset, long DelayUs)
{
    /// <summary>Include the successful completion in combat replay output.</summary>
    public bool ReportCompletion { get; init; }

    public bool IsValid() => DelayUs > 0 && Offset != Vec3.Zero && Finite(Offset);

    internal static bool Finite(Vec3 value) =>
        double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z);
}

public static class DelayedDisplacement
{
    internal const int StartCode = 11;
    internal const int CompleteCode = 12;

    public static EventSeed Start(long timeUs, long orderKey, EntityId ship, int requestIndex) =>
        new(timeUs, EvePhases.Id(EvePhase.PreDecisionReload), orderKey, EveModules.Id(EveModule.Space),
            StartCode, ship, requestIndex, -1);
}

internal sealed partial class SpaceModule
{
    private void StartDisplacement(in ScheduledEvent item, ModuleContext context)
    {
        var ship = item.Data.Entity;
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var inSpace = defense.InSpace(ship);
        ProjectionFacts.Command(definition, context, item, ship, EntityId.None, EntityId.None,
            inSpace, inSpace ? EveReason.None : EveReason.EntityNotInSpace);
        if (!inSpace) return;
        var request = definition.Displacements[(int)item.Data.Token];
        // Use the existing pre-decision phase. Ship motion, guidance and warp arrivals run first.
        context.Schedule(new(checked(context.TimeUs + request.DelayUs),
            EvePhases.Id(EvePhase.PreDecisionRepair), item.Data.OrderKey, context.Id,
            DelayedDisplacement.CompleteCode, ship, item.Data.Token, 0));
    }

    private void CompleteDisplacement(in ScheduledEvent item, ModuleContext context)
    {
        var ship = item.Data.Entity;
        if (!context.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).InSpace(ship)) return;
        var request = definition.Displacements[(int)item.Data.Token];
        Advance(ship, context.TimeUs);
        Displace(ship, request.Offset);
        if (definition.ReplayProjection && request.ReportCompletion)
        {
            var completion = context.Emit((int)ProjectionFact.DisplacementCompleted, ship, EntityId.None,
                EntityId.None, 0);
            ProjectionFacts.CommandIdentity(context, ship, EntityId.None, EntityId.None,
                completion, item.Data.OrderKey);
        }
    }

    private void Displace(EntityId ship, Vec3 offset)
    {
        var anchor = rows.Read(ship);
        var position = anchor.Position + offset;
        if (!DisplacementRequest.Finite(position)) throw new ArithmeticException("Non-finite displacement endpoint.");
        rows.Write(ship, anchor with { Position = position });
    }
}
