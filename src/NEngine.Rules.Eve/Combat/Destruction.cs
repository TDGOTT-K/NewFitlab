using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Damage owns hull death; each receiver clears its own state at the damage settle point.</summary>
internal static class Destruction
{
    internal const int Command = -1;

    internal static void Notify(ModuleContext context, EntityId ship)
    {
        var data = new CommandData(ship, ship, EntityId.None, Command, 0, 0);
        context.Send(EveModules.Id(EveModule.Targeting), data);
        context.Send(EveModules.Id(EveModule.Turrets), data);
        context.Send(EveModules.Id(EveModule.Capacitor), data);
    }
}
