using System.Globalization;

namespace NEngine.Admission.NativeFitting;

public static class EveOrdinaryHullValidation
{
    public static EveOrdinaryHullResult Validate(EveFitInstancePlan originalPlan)
    {
        var definitions = originalPlan.Definitions.ToDictionary(d => d.Record.Id);
        var dogma = originalPlan.Data.TypeDogma.ToDictionary(d => d.Record.Id);
        var ship = originalPlan.Instances[1];
        var modules = new List<EveOrdinaryHullModule>();
        var diagnostics = new List<EveOrdinaryHullDiagnostic>();
        var moduleIndex = 0;
        for (var index = 0; index < originalPlan.Instances.Count; index++)
        {
            var module = originalPlan.Instances[index];
            if (module.CategoryId != 7) continue;
            var rules = new List<EveOrdinaryHullRule>();
            foreach (var (id, value) in module.Attributes)
            {
                var definition = definitions[id];
                var group = definition.Name.StartsWith("canFitShipGroup", StringComparison.Ordinal);
                var type = definition.Name.StartsWith("canFitShipType", StringComparison.Ordinal)
                    || definition.Name == "fitsToShipType";
                if (!group && !type) continue;
                if (definition.UnitId != (group ? 115 : 116) || value.Value <= 0
                    || value.Value > int.MaxValue || value.Value != Math.Truncate(value.Value))
                    return new(originalPlan, modules, diagnostics,
                        new(module, moduleIndex, index, id, value, definition));
                rules.Add(new(id, group ? EveOrdinaryHullRuleKind.Group : EveOrdinaryHullRuleKind.Type,
                    (int)value.Value, value, definition));
            }
            dogma.TryGetValue(module.TypeId, out var metadata);
            var origin = new EveOrdinaryHullModule(module, moduleIndex, index, metadata, rules);
            modules.Add(origin);
            var allows = rules.Count == 0;
            foreach (var rule in rules)
                if (rule.Identifier == (rule.Kind == EveOrdinaryHullRuleKind.Group ? ship.GroupId : ship.TypeId))
                    allows = true;
            if (!allows)
            {
                var dependencies = new List<string>();
                foreach (var rule in rules)
                    dependencies.Add(module.Id + "/" + rule.AttributeId.ToString(CultureInfo.InvariantCulture));
                dependencies.Sort(StringComparer.Ordinal);
                diagnostics.Add(new(origin, new(origin, dependencies)));
            }
            moduleIndex++;
        }
        return new(originalPlan, modules, diagnostics, null);
    }
}
