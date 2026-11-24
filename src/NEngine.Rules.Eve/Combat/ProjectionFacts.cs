using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Opt-in numerical facts for cold replay projection; no UI, strings, JSON or allocations in ticks.</summary>
public enum ProjectionFact
{
    RadialPulseResolved = 10015, // 10014 is reserved for authored displacement completion (#1016).
    PositionX = 10001, PositionY, PositionZ, ProjectileSpawned, ProjectileRemoved,
    AppliedShield, AppliedArmor, AppliedHull, LockStarted, LockCompleted, Deactivated, CommandIdentity,
    RadialPulseHit, DisplacementCompleted,
}

internal static class ProjectionFacts
{
    // Replay commands reserve the unused scalar as a tag; OrderKey retains their full sequence identity.
    internal static void Command(CombatDefinition definition, ModuleContext context, in ScheduledEvent item,
        EntityId source, EntityId target, EntityId subject, bool accepted = true, EveReason reason = EveReason.None)
    {
        if (item.Data.Value == -2) return;
        var outcome = context.Emit((int)(accepted
            ? EveEvent.CommandAccepted : EveEvent.CommandRejected), source, target, subject, 0,
            reason: (int)reason);
        var spaceCommand = item.Data.Module == EveModules.Id(EveModule.Space)
            && (item.Data.Code is >= 2 and <= 6 or 8 || RadialPulse.IsPulseCode(item.Data.Code));
        if (!definition.ReplayProjection || item.Data.Value != -1 && !spaceCommand
            && item.Data.Module != StationFactory.Module) return;
        CommandIdentity(context, source, target, subject, outcome, item.Data.OrderKey);
    }

    internal static void CommandIdentity(ModuleContext context, EntityId source, EntityId target, EntityId subject,
        long cause, long commandSeq)
    {
        // Split the integer so no command sequence loses precision in the numerical fact payload.
        context.Emit((int)ProjectionFact.CommandIdentity, source, target, subject,
            unchecked((uint)commandSeq), cause, (int)(commandSeq >> 32));
    }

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
