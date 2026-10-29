using System.Collections.Generic;
using System.Linq;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public enum SkillPrerequisiteUnavailableReason : byte
{
    IncompletePair, InvalidPair, MissingSkillDeclaration, PrerequisiteNotASkill,
    UnavailableSlotDefinitions, UnknownPrerequisiteSkill
}

public sealed record SkillPrerequisiteUnavailable(int TypeId, int? Slot, SkillPrerequisiteUnavailableReason Reason);
public sealed record SkillPrerequisiteRaise(int TypeId, int FromLevel, int ToLevel, bool WasExplicit);
public sealed record SkillPrerequisiteResult(SkillProfile Profile, IReadOnlyList<SkillPrerequisiteRaise> RaisedSkills,
    IReadOnlyList<int> EvaluatedTypeIds, IReadOnlyList<SkillPrerequisiteUnavailable> Unavailable)
{
    public bool Complete => Unavailable.Count == 0;
}

/// <summary>Explicit, stateless raise-only adjustment of selected roots, never a save or training plan.</summary>
public sealed class SkillPrerequisites(StaticData data)
{
    private readonly SkillRequirementMetadata metadata = new(data);

    /// <summary>Consumes admitted known skill roots and a profile with known skill IDs and levels 0..5.</summary>
    public SkillPrerequisiteResult Adjust(IReadOnlyList<int> typeIds, SkillProfile source)
    {
        var levels = new SortedDictionary<int, int>();
        foreach (var (id, level) in source.Levels) levels.Add(id, level);
        var profile = new SkillProfile(levels, source.DefaultLevel);
        var roots = new SortedSet<int>(typeIds);
        var queue = new Queue<int>(roots.Where(id => profile.Level(id) > 0));
        var evaluated = new SortedSet<int>();
        var unavailable = new List<SkillPrerequisiteUnavailable>();
        while (queue.TryDequeue(out var id))
        {
            // Requirements depend on the declaration, not current level. Cycles need no recursion/revisits.
            if (!evaluated.Add(id)) continue;
            foreach (var requirement in metadata.Read(data.Type(id), unavailable))
            {
                if (profile.Level(requirement.SkillTypeId) < requirement.Level)
                    levels[requirement.SkillTypeId] = requirement.Level;
                queue.Enqueue(requirement.SkillTypeId);
            }
        }
        var raised = new List<SkillPrerequisiteRaise>();
        foreach (var (id, level) in levels)
            if (level > source.Level(id))
                raised.Add(new(id, source.Level(id), level, source.Levels.ContainsKey(id)));
        var diagnostics = unavailable.OrderBy(d => d.TypeId).ThenBy(d => d.Slot).ThenBy(d => d.Reason).ToArray();
        return new(profile, raised, evaluated.ToArray(), diagnostics);
    }
}
