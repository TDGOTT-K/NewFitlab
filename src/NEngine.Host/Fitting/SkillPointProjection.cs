using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record SkillPointInput(int TypeId, int Level, long? ReportedSkillPoints = null);
public sealed record SkillPointRequest(string SchemaVersion, IReadOnlyList<SkillPointInput> Skills);
public sealed record SkillPointRow(int TypeId, int Level, IReadOnlyList<long?>? Thresholds,
    long? MinimumSkillPoints, string? UnavailableReason, long? ReportedSkillPoints, int? ProjectedLevel);
public sealed record SkillPointRule(string Version, string Implementation, string Revision, string SourcePath,
    string SourceSha256, string SourceUrl, string Confidence, int RankAttributeId, string Rounding);
public sealed record SkillPointResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, SkillPointRule Rule, string SkillPointSemantics, bool Complete,
    long? MinimumTotal, long KnownMinimumSubtotal, IReadOnlyList<SkillPointRow> Skills);

/// <summary>Explicit local-level minima, not account SP, effective levels or a training planner.</summary>
public sealed class SkillPointProjection(StaticData data)
{
    public const string Version = "skill-points-v1";
    public const int MaxSkills = 2000;
    public const string ReferenceRevision = "53ac75391ce1673a2fb591e676a351d10ef51c26";
    public static SkillPointRule Rule { get; } = new("skill-level-sp-v1", "legacy", ReferenceRevision,
        "src/NEngine.Core/Data/EveSkillPoints.cs",
        "9e5220f1519a734a0c2896855b1ada6d72ac858d7004ef5fcd86fe28b0bf8104",
        "https://wiki.eveuniversity.org/Skills_and_learning", "medium", 275, "nearestMidpointAwayFromZero");

    public SkillPointResponse Project(SkillPointRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        if (request.Skills.Count > MaxSkills) throw RpcFault.InvalidParams("At most 2000 explicit skills are allowed.");
        var seen = new HashSet<int>();
        var rows = new List<SkillPointRow>();
        long subtotal = 0;
        var complete = true;
        foreach (var skill in request.Skills)
        {
            if (skill is null) throw RpcFault.InvalidParams("skills cannot contain null.");
            if (skill.TypeId < 1 || skill.Level is < 0 or > 5)
                throw RpcFault.InvalidParams("Positive typeId and level 0..5 are required.");
            if (skill.ReportedSkillPoints is < 0 or > CharacterSkillContract.MaxSafeInteger)
                throw RpcFault.InvalidParams("reportedSkillPoints must be a nonnegative JSON-safe integer or null.");
            if (!seen.Add(skill.TypeId)) throw RpcFault.InvalidParams($"Duplicate skill typeId {skill.TypeId}.");
            var row = ProjectSkill(skill);
            rows.Add(row);
            if (row.MinimumSkillPoints is { } minimum)
            {
                if (minimum > CharacterSkillContract.MaxSafeInteger - subtotal)
                    throw RpcFault.InvalidParams("Selected minimum total exceeds the JSON-safe integer range.");
                subtotal += minimum;
            }
            else complete = false;
        }
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, Rule,
            "minimumAtRequestedLevels", complete, complete ? subtotal : null, subtotal, rows);
    }

    private SkillPointRow ProjectSkill(SkillPointInput skill)
    {
        var result = SkillPoints.Compute(data, skill.TypeId, skill.Level, skill.ReportedSkillPoints);
        var reason = result.UnavailableReason switch
        {
            null => null,
            SkillPointUnavailable.UnknownSkillType => "unknownSkillType",
            SkillPointUnavailable.NotASkill => "notASkill",
            SkillPointUnavailable.MissingSkillTimeConstant => "missingSkillTimeConstant",
            SkillPointUnavailable.InvalidSkillTimeConstant => "invalidSkillTimeConstant",
            _ => throw new InvalidOperationException("Unknown skill-point availability.")
        };
        return new(skill.TypeId, skill.Level, result.Thresholds, result.MinimumSkillPoints, reason,
            skill.ReportedSkillPoints, result.ProjectedLevel);
    }
}
