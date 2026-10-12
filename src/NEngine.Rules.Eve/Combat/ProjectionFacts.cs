using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Opt-in numerical facts for cold replay projection; no UI, strings, JSON or allocations in ticks.</summary>
public enum ProjectionFact
{
    PositionX = 10001, PositionY, PositionZ, ProjectileSpawned, ProjectileRemoved,
    AppliedShield, AppliedArmor, AppliedHull, LockStarted, LockCompleted, Deactivated,
}

internal static class ProjectionFacts
{
    internal static void Beam(ModuleContext context, CombatDefinition definition, long cause,
        EntityId source, EntityId target, EntityId subject)
    {
        if (!definition.ReplayProjection) return;
        var space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        Position(context, source, target, subject, cause, space.Read(source).Position, 1);
        Position(context, source, target, subject, cause, space.Read(target).Position, 2);
    }

    // Point-mount-v1: this slice has no mesh/hardpoint data. Mount and hit/miss anchor are body positions.
    internal static void Position(ModuleContext context, EntityId source, EntityId target, EntityId subject,
        long cause, Vec3 position, int role)
    {
        context.Emit((int)ProjectionFact.PositionX, source, target, subject, position.X, cause, role);
        context.Emit((int)ProjectionFact.PositionY, source, target, subject, position.Y, cause, role);
        context.Emit((int)ProjectionFact.PositionZ, source, target, subject, position.Z, cause, role);
    }
}
