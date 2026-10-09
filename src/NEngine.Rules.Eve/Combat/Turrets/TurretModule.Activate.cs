using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Cycles;

namespace NEngine.Rules.Eve.Combat.Turrets;

internal sealed partial class TurretModule
{
    /// <summary>
    /// One due turret, frozen ActivateDueAbilities order for a Turret ability:
    /// reload instead of firing when empty; failure chain; pay; consume; Activated; AmmunitionConsumed;
    /// WeaponSampled; roll; TurretResolved; damage command. Branches for spool, heat, crystals, scripts,
    /// modes and effects are other modules' work and are rejected at admission until migrated.
    /// </summary>
    private void Activate(EntityId entity, ModuleContext context)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        var now = context.TimeUs;
        var ship = definition.Ship(module.Ship);
        if (row.Ammo < module.AmmoPerActivation && module.AutomaticReload && row.Reserve > 0)
        {
            StartReload(entity, module, row, context);
            return;
        }
        var target = definition.Ship(row.Target);
        var failure = Failure(module, row, ship, target, now);
        if (failure != EveReason.None)
        {
            var active = row.Active && failure is not (EveReason.NoAmmo or EveReason.TargetUnavailable);
            var retry = ModuleCycle.RetryAfterFailure(active, now, module.CycleUs);
            rows.Write(entity, row with { Active = active, RetryAtUs = retry });
            context.Emit((int)EveEvent.ActivationFailed, ship, target, entity, 0, reason: (int)failure);
            if (active) Reschedule(context, entity, row.ReadyAtUs, retry);
            return;
        }
        if (module.CapacitorCost != 0)
            capacitorCommands.Spend(ship, entity, module.CapacitorCost);
        var activations = row.Activations + 1;
        var ready = checked(now + module.CycleUs);
        rows.Write(entity, row with
        {
            Activations = activations, Ammo = row.Ammo - module.AmmoPerActivation, ReadyAtUs = ready,
            RetryAtUs = ModuleCycle.NoTime, Consumed = row.Consumed + module.AmmoPerActivation,
        });
        var activation = context.Emit((int)EveEvent.Activated, ship, target, entity, module.CapacitorCost);
        if (module.AmmoPerActivation > 0)
            context.Emit((int)EveEvent.AmmunitionConsumed, ship, EntityId.None, entity, module.AmmoPerActivation,
                activation);
        context.Emit((int)EveEvent.WeaponSampled, ship, target, entity, module.Damage, activation);
        if (module.Kind == ModuleKind.Missile)
            missileCommands!.Launch(ship, target, entity, activation);
        else
        {
            var shot = Shoot(module, ship, target, activations);
            var reason = shot.Wrecking ? EveReason.Wrecking : shot.Hit ? EveReason.Hit : EveReason.Miss;
            context.Emit((int)EveEvent.TurretResolved, ship, target, entity, shot.Applied, activation, (int)reason);
            if (shot.Hit)
                defenseCommands.Damage(ship, target, entity, activation, shot.Applied, module.Profile);
        }
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, (int)TurretEvent.Activate));
    }

    /// <summary>Frozen failure chain restricted to the branches a fitted turret can reach.</summary>
    private EveReason Failure(in FittedModule module, in TurretRow row, EntityId ship, EntityId target, long now)
    {
        if (row.Ammo < module.AmmoPerActivation) return EveReason.NoAmmo;
        if (capacitor.Amount(ship, now) < module.CapacitorCost) return EveReason.InsufficientCapacitor;
        if (!defense.InSpace(target)) return EveReason.TargetUnavailable;
        var lockFailure = targeting.Failure(ship, target);
        if (lockFailure != EveReason.None) return lockFailure;
        return module.Kind == ModuleKind.Turret && space.Distance(ship, target) == 0
            ? EveReason.CoincidentGeometry : EveReason.None;
    }

    private TurretShot Shoot(in FittedModule module, EntityId ship, EntityId target, long activations)
    {
        var source = space.Read(ship);
        var victim = space.Read(target);
        var angular = TurretMath.Angular(source.Position, source.Velocity, victim.Position, victim.Velocity,
            out var distance);
        var chance = TurretMath.Chance(distance, angular, definition.Ships[target.Index].SignatureRadius,
            module.Range, module.Tracking, module.SignatureResolution, module.Falloff);
        return TurretMath.Roll(chance, module.HitSample!.Sample(activations), module.Damage);
    }

    /// <summary>A cycle already due (for example after a reload) runs later in this same boundary.</summary>
    private static void Reschedule(ModuleContext context, EntityId entity, long readyAtUs, long retryAtUs) =>
        context.Schedule(ModuleCycle.Activation(context.Id, entity,
            System.Math.Max(context.TimeUs, ModuleCycle.Due(readyAtUs, retryAtUs)), (int)TurretEvent.Activate));
}
