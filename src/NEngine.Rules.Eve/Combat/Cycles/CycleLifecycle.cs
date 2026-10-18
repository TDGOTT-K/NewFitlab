using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Cycles;

/// <summary>Lifecycle removal bypasses ordinary paid-cycle stop; each owner clears its own state.</summary>
internal static class CycleLifecycle
{
    internal static void Notify(CombatDefinition definition, ModuleContext context, EntityId ship)
    {
        if (!definition.ReplayProjection) return;
        var fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            var entity = definition.Module(m);
            var module = fitted.Resolve(entity);
            // Weapons have a ship-level lifecycle command, including their mutable target/timer state.
            if (module.Kind is ModuleKind.Turret or ModuleKind.Missile || module.IsDroneWeapon) continue;
            if (definition.Ship(module.Ship) != ship
                && (!module.HasTarget || definition.Ship(module.Target) != ship)) continue;
            context.Send(EveModules.Id(ReplayControls.Owner(module.Kind)),
                new(ship, ship, entity, ReplayControls.Death, 0, 0));
        }
    }
}
