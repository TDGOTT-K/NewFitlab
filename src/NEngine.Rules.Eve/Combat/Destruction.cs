using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Damage owns hull death; each receiver clears its own state at the damage settle point.</summary>
internal static class Destruction
{
    internal const int Command = -1;

    internal static void Notify(ModuleContext context, EntityId ship, CombatDefinition definition, FittedApi fitted)
    {
        var data = new CommandData(ship, ship, EntityId.None, Command, 0, 0);
        context.Send(EveModules.Id(EveModule.Targeting), data);
        context.Send(EveModules.Id(EveModule.Turrets), data);
        context.Send(EveModules.Id(EveModule.Capacitor), data);
        if (!definition.ReplayProjection) return;
        if (definition.HasDrones) context.Send(EveModules.Id(EveModule.Drones), data);
        CycleLifecycle.Notify(definition, fitted, context, ship);
    }
}
