using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryPersonalMicroJump
{
    // Frozen ordinary dispatch reaches validation only after its state gate.
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        try
        {
            var id = raw.GetProperty("_key").GetInt32();
            if (id != 4921 || !reference.IsDefault || module.CategoryId != 7 || module.GroupId != 1189
                || !module.RequiredSkills.ContainsKey(4385)
                || raw.GetProperty("name").GetString() != "microJumpDrive"
                || raw.GetProperty("guid").GetString() != "effects.MicroJumpDriveEngage"
                || raw.GetProperty("effectCategoryID").GetInt32() != 1
                || raw.GetProperty("durationAttributeID").GetInt32() != 73
                || raw.GetProperty("dischargeAttributeID").GetInt32() != 6
                || raw.TryGetProperty("modifierInfo", out _) || raw.GetProperty("isOffensive").GetBoolean()
                || new[] { "isAssistance", "isWarpSafe", "rangeChance", "electronicChance",
                    "propulsionChance", "disallowAutoRepeat" }.Any(key => raw.GetProperty(key).GetBoolean()))
                return Metadata(effect, "Reviewed default microjump effect, skill, group and flags required.");

            foreach (var (attribute, unit) in new[] { (73, 101), (6, 114), (669, 101), (973, 105) })
            {
                module.Attributes.TryGetValue(attribute, out var value);
                if (value is null || !double.IsFinite(value.Value) || value.Value < 0)
                    return Attribute(module, attribute, value?.Source ?? module.TypeSource);
                var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
                if (definition is null || definition.UnitId != unit)
                    return Attribute(module, attribute, definition?.Record ?? module.TypeSource);
            }
            return null;
        }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return Metadata(effect, "Incomplete or malformed microjump source metadata.");
        }
    }

    internal static List<EveDeclarativeEdge> Edges(EveFitInstance module)
        => [new(module.Id + ".4921.signature", module.Id, 973, module.ShipId, 552, 6, false, 4921, "default")];

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string detail)
        => new(EveDeclarativeFailure.Effect, "STATIC_MJD_METADATA", $"effects[{effect.Record.Id}]", null,
            detail, effect.Record);

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "STATIC_MJD_ATTRIBUTE", $"{module.Id}/{attribute}", null,
            $"Explicit finite dimensioned microjump input required: {attribute}", source);
}
