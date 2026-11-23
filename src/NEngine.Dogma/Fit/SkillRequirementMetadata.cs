using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Raw explicit SDE pairs: normalized RequiredSkills cannot distinguish absent levels from zero.</summary>
internal sealed class SkillRequirementMetadata
{
    private static readonly (int Skill, int Level)[] Pairs =
        [(182, 277), (183, 278), (184, 279), (1285, 1286), (1289, 1287), (1290, 1288)];
    private readonly StaticData data;
    private readonly bool[] available;
    private readonly bool hasSkillDeclaration;

    internal SkillRequirementMetadata(StaticData data)
    {
        this.data = data;
        hasSkillDeclaration = Definition(275, "skillTimeConstant");
        available = new bool[Pairs.Length];
        for (var i = 0; i < Pairs.Length; i++)
            available[i] = Definition(Pairs[i].Skill, $"requiredSkill{i + 1}")
                && Definition(Pairs[i].Level, $"requiredSkill{i + 1}Level");
    }

    internal IReadOnlyList<SkillRequirement> Read(TypeRow type, List<SkillPrerequisiteUnavailable> diagnostics)
    {
        // 275 is never injected from a type field or AttributeDef default by the importer. Its explicit
        // presence establishes a skill Dogma declaration, not a rank formula or account/training proof.
        if (!hasSkillDeclaration || !data.TryGetTypeAttribute(type, 275, out _))
            diagnostics.Add(new(type.TypeId, null, SkillPrerequisiteUnavailableReason.MissingSkillDeclaration));
        return ReadDirect(type, diagnostics);
    }

    internal IReadOnlyList<SkillRequirement> ReadDirect(TypeRow type, List<SkillPrerequisiteUnavailable> diagnostics)
    {
        var requirements = new List<SkillRequirement>();
        for (var i = 0; i < Pairs.Length; i++)
        {
            if (!available[i])
            {
                diagnostics.Add(new(type.TypeId, i + 1, SkillPrerequisiteUnavailableReason.UnavailableSlotDefinitions));
                continue;
            }
            var (skillAttribute, levelAttribute) = Pairs[i];
            var hasSkill = data.TryGetTypeAttribute(type, skillAttribute, out var id);
            var hasLevel = data.TryGetTypeAttribute(type, levelAttribute, out var level);
            // Sparse available declarations omit unused slots. A one-sided declaration is NOT unused.
            if (!hasSkill && !hasLevel) continue;
            SkillPrerequisiteUnavailableReason? reason = null;
            if (!hasSkill || !hasLevel) reason = SkillPrerequisiteUnavailableReason.IncompletePair;
            else if (!double.IsFinite(id) || id is < 1 or > int.MaxValue || id != Math.Truncate(id)
                || !double.IsFinite(level) || level is < 1 or > 5 || level != Math.Truncate(level))
                reason = SkillPrerequisiteUnavailableReason.InvalidPair;
            else if (!data.TryGetType((int)id, out var target))
                reason = SkillPrerequisiteUnavailableReason.UnknownPrerequisiteSkill;
            else if (target.CategoryId != 16) reason = SkillPrerequisiteUnavailableReason.PrerequisiteNotASkill;
            if (reason is { } unavailable) diagnostics.Add(new(type.TypeId, i + 1, unavailable));
            else requirements.Add(new((int)id, (int)level));
        }
        return requirements;
    }

    private bool Definition(int id, string name)
        => data.TryGetAttribute(id, out var definition) && data.Name(definition) == name;
}
