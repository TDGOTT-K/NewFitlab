using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

/// <summary>Explicit, stateless raise-only adjustment of selected local roots, never a save or training plan.</summary>
public sealed class SkillAdjustment(StaticData data)
{
    public const string Version = "skill-prerequisites-v1";
    public const int MaxRoots = 2000;
    private readonly SkillRequirementMetadata metadata = new(data);

    public SkillAdjustmentResponse Adjust(SkillAdjustmentRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        if (request.DataBuild != data.Build || request.DataSourceSha256 != data.SourceSha256)
            throw RpcFault.InvalidParams("Prerequisite data identity must match the loaded build and source SHA256.");
        if (request.TypeIds.Count > MaxRoots) throw RpcFault.InvalidParams("At most 2000 selected roots are allowed.");
        CheckLevel(request.Profile.DefaultLevel);
        var levels = new SortedDictionary<int, int>();
        foreach (var (id, level) in request.Profile.Levels)
        {
            RequireSkill(id); CheckLevel(level);
            levels.Add(id, level);
        }
        var roots = new SortedSet<int>();
        foreach (var id in request.TypeIds)
        {
            RequireSkill(id);
            if (!roots.Add(id)) throw RpcFault.InvalidParams($"Duplicate selected typeId {id}.");
        }
        var profile = new SkillProfile(levels, request.Profile.DefaultLevel);
        var queue = new Queue<int>(roots.Where(id => profile.Level(id) > 0));
        var evaluated = new SortedSet<int>();
        var unavailable = new List<SkillAdjustmentUnavailable>();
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
        var raised = new List<RaisedSkill>();
        foreach (var (id, level) in levels)
            if (level > request.Profile.Level(id))
                raised.Add(new(id, request.Profile.Level(id), level, request.Profile.Levels.ContainsKey(id)));
        var diagnostics = unavailable.OrderBy(d => d.TypeId).ThenBy(d => d.Slot).ThenBy(d => d.Reason,
            StringComparer.Ordinal).ToArray();
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256,
            "raiseSelectedPrerequisites", profile, raised, evaluated.ToArray(), diagnostics, diagnostics.Length == 0);
    }

    private void RequireSkill(int id)
    {
        if (!data.TryGetType(id, out var type) || type.CategoryId != 16)
            throw RpcFault.InvalidParams($"Expected an existing skill typeId, got {id}.");
    }

    private static void CheckLevel(int level)
    {
        if (level is < 0 or > 5) throw RpcFault.InvalidParams("Skill levels must be between 0 and 5.");
    }
}
