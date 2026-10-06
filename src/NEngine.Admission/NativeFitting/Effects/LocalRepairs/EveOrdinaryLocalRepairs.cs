using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryLocalRepairs
{
    // Dispatch calls this only for the reviewed local shield/hull/armor effects4/26/27.
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var (group, amount, skill) = effect.Record.Id switch
        {
            4 => (40, 68, 3416), 26 => (63, 83, 3393), _ => (62, 84, 3393)
        };
        var raw = effect.Record.Raw;
        if (effect.Record.Id == 26 && (!Text(raw, "name", "structureRepair")
            || !Text(raw, "guid", "effects.StructureRepair")))
            return Metadata(effect, "Hull repair effect signature differs from the reviewed source.");
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != group
            || !RequiresSkill(plan, module, skill) || !Number(raw, "effectCategoryID", 1)
            || !Number(raw, "durationAttributeID", 73) || !Number(raw, "dischargeAttributeID", 6)
            || raw.TryGetProperty("modifierInfo", out var modifiers)
                && (modifiers.ValueKind != JsonValueKind.Array || modifiers.GetArrayLength() != 0)
            || raw.TryGetProperty("fittingUsageChanceAttributeID", out _)
            || new[] { "rangeAttributeID", "falloffAttributeID", "resistanceAttributeID" }
                .Any(key => raw.TryGetProperty(key, out _)))
            return Metadata(effect, "Repair effect metadata or module family differs from the verified binding.");

        foreach (var (attribute, unit, positive) in new[] { (amount, 113, true), (73, 101, true), (6, 114, false) })
        {
            module.Attributes.TryGetValue(attribute, out var value);
            if (value is null || !double.IsFinite(value.Value) || (positive ? value.Value <= 0 : value.Value < 0))
                return Attribute(module, attribute, unit, value?.Source ?? module.TypeSource);
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            if (definition?.UnitId != unit)
                return Attribute(module, attribute, unit, definition?.Record ?? module.TypeSource);
        }
        return null;
    }

    // Frozen advanced families may require a specialist with the basic skill in its real prerequisite graph.
    // Membership here validates the source only; it never broadens skill modifier targeting.
    private static bool RequiresSkill(EveFitInstancePlan plan, EveFitInstance module, int expected)
    {
        var pending = new Queue<int>(module.RequiredSkills.Keys);
        var seen = new HashSet<int>();
        while (pending.TryDequeue(out var id))
        {
            if (id == expected) return true;
            if (!seen.Add(id)) continue;
            var skill = plan.Instances.SingleOrDefault(i => i.Id == "skill." + id
                && i.CategoryId == 16 && i.TypeId == id);
            if (skill is not null)
                foreach (var prerequisite in skill.RequiredSkills.Keys) pending.Enqueue(prerequisite);
        }
        return false;
    }

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string detail)
        => new(EveDeclarativeFailure.Effect, "EVE_REPAIR_METADATA", $"effects[{effect.Record.Id}]",
            null, detail, effect.Record);

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, int unit,
        EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "EVE_REPAIR_ATTRIBUTE", $"{module.Id}/{attribute}", null,
            $"Explicit valid {module.Id}/{attribute} with unit {unit} required.", source);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;
}
