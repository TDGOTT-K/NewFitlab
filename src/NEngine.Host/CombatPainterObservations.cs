using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Painter;

namespace NEngine.Host;

internal static class CombatPainterObservations
{
    public static void Project(in FittedModule module, in PainterRow row, string path,
        IDictionary<string, double> result)
    {
        result[path + "activations"] = row.Activations;
        result[path + "readyAtUs"] = row.ReadyAtUs;
        result[path + "active"] = row.Active ? 1 : 0;
        result[path + "retryAtUs"] = row.RetryAtUs;
        result[path + "painter/sourcePercent"] = module.PainterPercent!.Value;
        result[path + "painter/cycleUs"] = module.CycleUs;
        result[path + "painter/capacitorCost"] = module.CapacitorCost;
        result[path + "painter/range"] = module.Range;
        result[path + "painter/percent"] = row.Activations == 0 ? 0 : module.PainterPercent.Value;
        result[path + "painter/startedAtUs"] = row.StartedAtUs;
        result[path + "painter/expiresAtUs"] = row.ExpiresAtUs;
        result[path + "painter/active"] = row.EffectActive ? 1 : 0;
    }
}
