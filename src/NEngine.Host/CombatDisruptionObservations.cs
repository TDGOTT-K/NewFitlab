using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Disruption;

namespace NEngine.Host;

internal static class CombatDisruptionObservations
{
    internal static void Project(CombatDefinition definition, DisruptionApi api, EntityId entity, string path,
        IDictionary<string, double> result)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = api.Read(entity);
        result[path + "active"] = row.Active ? 1 : 0;
        result[path + "activations"] = row.Activations;
        result[path + "readyAtUs"] = row.ReadyAtUs;
        result[path + "retryAtUs"] = row.RetryAtUs;
        result[path + "disruption/activeChannels"] = row.EffectActive ? 3 : 0;
        result[path + "disruption/expiresAtUs"] = row.ExpiresAtUs;
        var p = module.Disruption!;
        void Channel(string name, double value)
        {
            var percent = row.ExpiresAtUs < 0 ? 0 : value;
            result[path + "disruption/" + name + "Percent"] = percent;
            result[path + "disruption/" + name + "EffectivePercent"] = percent;
        }
        Channel("tracking", p.Tracking); Channel("optimal", p.Optimal); Channel("falloff", p.Falloff);
    }
}
