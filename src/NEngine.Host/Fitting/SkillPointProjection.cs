using NEngine.Data;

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
        if (!data.TryGetType(skill.TypeId, out var type)) return Unavailable(skill, "unknownSkillType");
        if (type.CategoryId != 16) return Unavailable(skill, "notASkill");
        var thresholds = new long?[6];
        thresholds[0] = 0;
        string? reason = null;
        if (!data.TryGetTypeAttribute(type, 275, out var rank)) reason = "missingSkillTimeConstant";
        else if (!double.IsFinite(rank) || rank is <= 0 or > 1000) reason = "invalidSkillTimeConstant";
        else
        {
            // Adopt frozen EveSkillPoints.Analyze: round AFTER full rank scaling, never rank-one first.
            for (var level = 1; level <= 5; level++)
                thresholds[level] = checked((long)Math.Round(250 * rank * Math.Pow(2, 2.5 * (level - 1)),
                    MidpointRounding.AwayFromZero));
        }
        int? projectedLevel = null;
        if (reason is null && skill.ReportedSkillPoints is { } reported)
        {
            projectedLevel = 0;
            for (var level = 1; level <= 5; level++)
                if (reported >= thresholds[level]!.Value) projectedLevel = level;
        }
        return new(skill.TypeId, skill.Level, thresholds, thresholds[skill.Level], reason,
            skill.ReportedSkillPoints, projectedLevel);
    }

    private static SkillPointRow Unavailable(SkillPointInput skill, string reason)
        => new(skill.TypeId, skill.Level, null, null, reason, skill.ReportedSkillPoints, null);
}
