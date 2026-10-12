using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Damage owns hull death; each receiver clears its own state at the damage settle point.</summary>
internal static class Destruction
{
    internal const int Command = -1;

    internal static void Notify(ModuleContext context, EntityId ship, CombatDefinition definition)
    {
        var data = new CommandData(ship, ship, EntityId.None, Command, 0, 0);
        context.Send(EveModules.Id(EveModule.Targeting), data);
        context.Send(EveModules.Id(EveModule.Turrets), data);
        context.Send(EveModules.Id(EveModule.Capacitor), data);
        if (!definition.ReplayProjection) return;
        if (definition.HasDrones) context.Send(EveModules.Id(EveModule.Drones), data);
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            var module = context.Api<Fitted.FittedApi>(EveModules.Id(EveModule.Fitted)).Resolve(definition.Module(i));
            if (module.Kind is ModuleKind.Turret or ModuleKind.Missile || module.IsDroneWeapon) continue;
            if (definition.Ship(module.Ship) != ship
                && (!module.HasTarget || definition.Ship(module.Target) != ship)) continue;
            context.Send(EveModules.Id(ReplayControls.Owner(module.Kind)),
                data with { Subject = definition.Module(i), Code = ReplayControls.Death });
        }
    }
}
