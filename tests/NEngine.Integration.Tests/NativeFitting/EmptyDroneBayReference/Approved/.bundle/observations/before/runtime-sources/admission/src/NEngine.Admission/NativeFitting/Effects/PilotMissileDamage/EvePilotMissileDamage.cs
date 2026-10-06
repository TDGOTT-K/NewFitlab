using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EvePilotMissileDamage
{
    internal static EveOrdinaryEffectError? Append(EveFitInstancePlan instances, AdmittedEveStaticData data,
        List<EveDeclarativeEffectPlan> expansions)
    {
        var types = data.TypeDogma.ToDictionary(t => t.Record.Id);
        var definitions = data.Attributes.ToDictionary(a => a.Record.Id);
        var pilot = instances.Instances.Single(i => i.Id == "pilot");
        for (var i = 0; i < instances.Instances.Count; i++)
        {
            var module = instances.Instances[i];
            if (!module.Id.StartsWith("module.", StringComparison.Ordinal) || !module.Online
                || module.OtherId is null || module.GroupId is 481 or 589 or 4807
                || !types.TryGetValue(module.TypeId, out var type) || !type.Effects.Any(e => e.EffectId == 101))
                continue;
            var path = $"instances[{i}]/pilotMissileDamage";
            var effect = data.Effects.Single(e => e.Record.Id == 101);
            var charge = instances.Instances.Single(c => c.Id == module.OtherId);
            foreach (var id in new[] { 212, 114, 116, 117, 118 })
            {
                if (!definitions.TryGetValue(id, out var definition))
                    return new(EveOrdinaryEffectFailure.Capability, "PILOT_MISSILE_ATTRIBUTE_MISSING",
                        path + $"/attributes[{id}]");
                var item = id == 212 ? pilot : charge;
                if (!item.Attributes.ContainsKey(id) && !definition.DefaultValue.HasValue)
                    return new(EveOrdinaryEffectFailure.Capability, "PILOT_MISSILE_VALUE_MISSING",
                        path + $"/values[{item.Id}/{id}]");
            }
            expansions.Add(EveDeclarativeEffectPlan.PilotMissileDamage(instances, data, module, effect));
        }
        return null;
    }
}
