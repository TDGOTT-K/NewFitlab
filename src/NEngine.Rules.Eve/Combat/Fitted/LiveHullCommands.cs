using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

internal static class LiveHullCommands
{
    internal const int Refresh = 102;
}

internal sealed partial class FittedModuleState
{
    // Boundary scratch, drained after attribute settlement; never live across a snapshot.
    private bool[] hullChanges = [];
    private void HullChanged(EntityId ship)
    {
        if (definition.LiveControls) hullChanges[ship.Index] = true;
    }

    private void PublishHullChanges(ModuleContext context)
    {
        for (var s = 0; s < hullChanges.Length; s++)
        {
            if (!hullChanges[s]) continue;
            hullChanges[s] = false;
            var ship = new EntityId(s, 0);
            context.Send(EveModules.Id(EveModule.Defense), new(ship, ship, EntityId.None,
                LiveHullCommands.Refresh, 0, 0));
            context.Send(EveModules.Id(EveModule.Capacitor), new(ship, ship, EntityId.None,
                LiveHullCommands.Refresh, 0, 0));
            // Admit only reconciliation work; unrelated thermal changes must not expand the command batch.
            if (targeting.HasExcessPending(ship))
                context.Send(EveModules.Id(EveModule.Targeting), new(ship, ship, EntityId.None,
                    LiveHullCommands.Refresh, 0, 0));
        }
    }
}
