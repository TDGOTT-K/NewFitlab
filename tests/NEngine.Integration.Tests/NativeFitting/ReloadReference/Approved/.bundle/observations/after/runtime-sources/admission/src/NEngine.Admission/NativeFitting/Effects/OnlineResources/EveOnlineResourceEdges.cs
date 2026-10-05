using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOnlineResourceEdges
{
    internal static EveOrdinaryEffectError? Append(EveFitInstancePlan instances, AdmittedEveStaticData data,
        List<EveDeclarativeEffectPlan> expansions)
    {
        var dogma = data.TypeDogma.ToDictionary(d => d.Record.Id);
        var definitions = data.Attributes.ToDictionary(d => d.Record.Id);
        var ship = instances.Instances.Single(i => i.Id == "ship");
        var online = data.Effects.SingleOrDefault(e => e.Record.Id == 16);
        for (var i = 0; i < instances.Instances.Count; i++)
        {
            var module = instances.Instances[i];
            // Only fitted modules; ship modes, charges and skills are not installation slots.
            if (!module.Id.StartsWith("module.", StringComparison.Ordinal)) continue;
            var path = $"instances[{i}]/onlineResources";
            if (!dogma.TryGetValue(module.TypeId, out var type)
                || type.Effects.Count(e => e.EffectId is 12 or 13 or 11 or 2663) != 1)
                return new(EveOrdinaryEffectFailure.Capability, "SLOT_UNSUPPORTED", path);
            if (!module.Online) continue;
            if (online is null)
                return new(EveOrdinaryEffectFailure.Capability, "ONLINE_RESOURCE_EFFECT_MISSING", path);
            foreach (var id in new[] { 50, 49, 30, 15 })
            {
                if (!definitions.ContainsKey(id))
                    return new(EveOrdinaryEffectFailure.Capability, "ONLINE_RESOURCE_ATTRIBUTE_MISSING",
                        path + $"/attributes[{id}]");
                var item = id is 50 or 30 ? module : ship;
                if (!item.Attributes.ContainsKey(id) && !definitions[id].DefaultValue.HasValue)
                    return new(EveOrdinaryEffectFailure.Capability, "ONLINE_RESOURCE_VALUE_MISSING",
                        path + $"/values[{item.Id}/{id}]");
            }
            expansions.Add(EveDeclarativeEffectPlan.OnlineResources(instances, data, module, online));
        }
        return null;
    }
}
