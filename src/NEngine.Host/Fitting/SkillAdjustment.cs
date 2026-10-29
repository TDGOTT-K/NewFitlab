using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

/// <summary>Admission and wire projection for explicit Dogma prerequisite adjustment.</summary>
public sealed class SkillAdjustment(StaticData data)
{
    public const string Version = "skill-prerequisites-v1";
    public const int MaxRoots = 2000;
    private readonly SkillPrerequisites prerequisites = new(data);

    public SkillAdjustmentResponse Adjust(SkillAdjustmentRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        if (request.DataBuild != data.Build || request.DataSourceSha256 != data.SourceSha256)
            throw RpcFault.InvalidParams("Prerequisite data identity must match the loaded build and source SHA256.");
        if (request.TypeIds.Count > MaxRoots) throw RpcFault.InvalidParams("At most 2000 selected roots are allowed.");
        CheckLevel(request.Profile.DefaultLevel);
        foreach (var (id, level) in request.Profile.Levels)
        {
            RequireSkill(id); CheckLevel(level);
        }
        var roots = new SortedSet<int>();
        foreach (var id in request.TypeIds)
        {
            RequireSkill(id);
            if (!roots.Add(id)) throw RpcFault.InvalidParams($"Duplicate selected typeId {id}.");
        }
        var result = prerequisites.Adjust(request.TypeIds, request.Profile);
        var raised = result.RaisedSkills.Select(r => new RaisedSkill(r.TypeId, r.FromLevel, r.ToLevel,
            r.WasExplicit)).ToArray();
        var diagnostics = result.Unavailable.Select(d => new SkillAdjustmentUnavailable(d.TypeId, d.Slot,
            Reason(d.Reason))).ToArray();
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256,
            "raiseSelectedPrerequisites", result.Profile, raised, result.EvaluatedTypeIds,
            diagnostics, result.Complete);
    }

    private static string Reason(SkillPrerequisiteUnavailableReason reason) => reason switch
    {
        SkillPrerequisiteUnavailableReason.MissingSkillDeclaration => "missingSkillDeclaration",
        SkillPrerequisiteUnavailableReason.UnavailableSlotDefinitions => "unavailableSlotDefinitions",
        SkillPrerequisiteUnavailableReason.IncompletePair => "incompletePair",
        SkillPrerequisiteUnavailableReason.InvalidPair => "invalidPair",
        SkillPrerequisiteUnavailableReason.UnknownPrerequisiteSkill => "unknownPrerequisiteSkill",
        SkillPrerequisiteUnavailableReason.PrerequisiteNotASkill => "prerequisiteNotASkill",
        _ => throw new InvalidOperationException("Unknown prerequisite availability.")
    };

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
