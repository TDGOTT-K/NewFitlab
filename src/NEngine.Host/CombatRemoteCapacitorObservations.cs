using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.RemoteCapacitor;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Host;

internal static class CombatRemoteCapacitorObservations
{
    internal static void Project(CombatDefinition definition, FittedApi fitted, SpaceApi space,
        FittedModule module, RemoteCapacitorRow row, string path, IDictionary<string, double> result)
    {
        var source = definition.Ship(module.Ship);
        var slots = module.RemoteCapacitor!;
        result[path + "active"] = row.Active ? 1 : 0;
        result[path + "activations"] = row.Activations;
        result[path + "readyAtUs"] = row.ReadyAtUs;
        result[path + "retryAtUs"] = row.RetryAtUs;
        result[path + "sourceAmount"] = fitted.Attribute(source, slots.Amount);
        result[path + "cycleUs"] = fitted.Attribute(source, slots.Cycle) * 1000;
        result[path + "capacitorCost"] = fitted.Attribute(source, slots.Cost);
        result[path + "range"] = fitted.Attribute(source, slots.Range);
        result[path + "distance"] = space.Distance(source, definition.Ship(module.Target));
        result[path + "energy/timeUs"] = row.ResolvedAtUs;
        result[path + "energy/requested"] = row.Requested;
        result[path + "energy/applied"] = row.Applied;
        result[path + "energy/sourceBefore"] = row.SourceAmount;
        result[path + "energy/sourceAfter"] = row.SourceAmount;
        result[path + "energy/targetBefore"] = row.TargetBefore;
        result[path + "energy/targetAfter"] = row.TargetAfter;
        result[path + "energy/rangeMultiplier"] = row.ResolvedAtUs < 0 ? 0 : 1;
    }
}
