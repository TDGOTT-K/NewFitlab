using NEngine.Admission.EveStaticData;
using System.Text.Json;

namespace NEngine.Admission.NativeFitting;

internal sealed record EveReviewedModifier(string Domain, string Function, int Target, int From,
    int Operation, int? Skill = null, int? Group = null, int? Effect = null);
internal sealed record EveReviewedEffect(int Id, string Metadata, EveReviewedModifier[] Modifiers);

internal static partial class EveOrdinarySignatures
{
    internal static bool Matches(EveFitInstance item, EveEffectMetadata effect)
    {
        var source = Sources.FirstOrDefault(s => s.Type == item.TypeId && s.Group == item.GroupId
            && s.Category == item.CategoryId);
        if (source is null || !source.Effects.Contains(effect.Record.Id)) return false;
        var expected = First.Concat(Second).Single(e => e.Id == effect.Record.Id);
        if (Metadata(effect.Record.Raw) != expected.Metadata) return false;
        // Empty is a dispatch boundary, never a declaration success or an early cardinality refusal.
        if (effect.Modifiers.Count == 0) return true;
        if (effect.Modifiers.Count != expected.Modifiers.Length) return false;
        for (var n = 0; n < effect.Modifiers.Count; n++)
            if (!Matches(effect.Modifiers[n], expected.Modifiers[n])) return false;
        return true;
    }

    private static string Metadata(JsonElement raw) => string.Join(";", raw.EnumerateObject()
        .Where(p => p.Name is not ("_key" or "description" or "displayName" or "iconID" or "published"
            or "modifierInfo"))
        .OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Name + "=" + p.Value.GetRawText()));

    private static bool Matches(EveModifierMetadata m, EveReviewedModifier expected)
    {
        if (m.Domain != expected.Domain || m.Function != expected.Function) return false;
        if (m.ModifiedAttributeId is { } target && target != expected.Target) return false;
        if (m.ModifyingAttributeId is { } from && from != expected.From) return false;
        if (m.Operation is >= -1 and <= 7 && m.Operation != expected.Operation) return false;
        if (m.SkillTypeId is { } skill && skill != expected.Skill) return false;
        if (m.GroupId is { } group && group != expected.Group) return false;
        if (m.EffectId != expected.Effect) return false;
        foreach (var property in m.Raw.EnumerateObject())
        {
            if (property.Name is "domain" or "func" or "operation" or "modifiedAttributeID"
                or "modifyingAttributeID") continue;
            if (property.Name == "skillTypeID" && expected.Skill.HasValue) continue;
            if (property.Name == "groupID" && expected.Group.HasValue) continue;
            if (property.Name == "effectID" && expected.Effect.HasValue) continue;
            return false;
        }
        return true;
    }
}

