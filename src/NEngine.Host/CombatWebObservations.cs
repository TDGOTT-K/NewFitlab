using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Web;

namespace NEngine.Host;

internal static class CombatWebObservations
{
    public static void Project(in FittedModule module, in WebRow row, string path,
        IDictionary<string, double> result)
    {
        result[path + "activations"] = row.Activations;
        result[path + "readyAtUs"] = row.ReadyAtUs;
        result[path + "active"] = row.Active ? 1 : 0;
        result[path + "retryAtUs"] = row.RetryAtUs;
        result[path + "web/sourcePercent"] = module.WebPercent!.Value;
        result[path + "web/cycleUs"] = module.CycleUs;
        result[path + "web/capacitorCost"] = module.CapacitorCost;
        result[path + "web/range"] = module.Range;
        result[path + "web/percent"] = row.Activations == 0 ? 0 : module.WebPercent.Value;
        result[path + "web/startedAtUs"] = row.StartedAtUs;
        result[path + "web/expiresAtUs"] = row.ExpiresAtUs;
        result[path + "web/active"] = row.EffectActive ? 1 : 0;
    }
}
