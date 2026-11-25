using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record PlanSlotRequest(string Kind, int Slot, int TypeId)
{
    internal PilotPlanSlot Admit()
    {
        var kind = Kind switch
        {
            "implant" => PilotPlanKind.Implant,
            "booster" => PilotPlanKind.Booster,
            _ => throw RpcFault.InvalidParams("Plan kind must be implant or booster."),
        };
        if (Slot <= 0 || TypeId <= 0) throw RpcFault.InvalidParams("Plan slot and typeId must be positive.");
        return new(kind, Slot, TypeId);
    }

    internal static PlanSlotRequest Project(PilotPlanSlot row)
        => new(row.Kind == PilotPlanKind.Implant ? "implant" : "booster", row.Slot, row.TypeId);
}

public sealed record PilotPlanRequest(string SchemaVersion, IReadOnlyList<PlanSlotRequest> Items,
    string PilotMode, SkillProfile Profile, PlanSlotRequest? Selected = null);

/// <summary>Admits one captured draft, with independently bound plan content and pilot identity.</summary>
internal sealed partial class PilotPlanAnalysis(StaticData data)
{
    public const string Version = "pilot-plan-v1";
    public const int MaxItems = 32, MaxLevels = 1000;
    private readonly PilotPlan plan = new(data);

    public object Analyze(JsonElement parameters)
        => parameters.ValueKind == JsonValueKind.Object
            && parameters.TryGetProperty("schemaVersion", out var version)
            && version.ValueKind == JsonValueKind.String && version.ValueEquals(SelectionVersion)
            ? AnalyzeSelection(CharacterSkillContract.Read<PilotPlanSelectionRequest>(parameters))
            : Analyze(CharacterSkillContract.Read<PilotPlanRequest>(parameters));

    public object Analyze(PilotPlanRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        CheckCount(request.Items.Count);
        CheckPilot(request.PilotMode, request.Profile);
        var rows = OrderRows(request.Items.Select(row => row?.Admit() ?? throw NullItem()));
        return AnalyzeDraft(new(Version, rows, request.PilotMode, request.Profile,
            AdmitFocus(request.Selected, rows), PlanHash(rows, null), ProfileHash(request.PilotMode, request.Profile),
            null, null));
    }

    private static PilotPlanSlot[] OrderRows(IEnumerable<PilotPlanSlot> draft)
    {
        var rows = draft.OrderBy(row => row.Kind).ThenBy(row => row.Slot).ToArray();
        if (rows.Select(row => (row.Kind, row.Slot)).Distinct().Count() != rows.Length)
            throw RpcFault.InvalidParams("Duplicate plan kind and slot.");
        if (rows.Select(row => row.TypeId).Distinct().Count() != rows.Length)
            throw RpcFault.InvalidParams("Duplicate plan typeId.");
        return rows;
    }

    private static PilotPlanSlot? AdmitFocus(PlanSlotRequest? focusRequest, IReadOnlyList<PilotPlanSlot> rows)
    {
        var selected = focusRequest?.Admit();
        if (selected is not null && !rows.Contains(selected))
            throw RpcFault.InvalidParams("Selection must match a captured kind, slot and typeId.");
        return selected;
    }

    private static string PlanHash(IReadOnlyList<PilotPlanSlot> rows, IReadOnlyDictionary<int, int[]>? choices)
        => choices is null
            ? Hash(rows.Select(row => new object[] { PlanSlotRequest.Project(row).Kind, row.Slot, row.TypeId }))
            : Hash(new object[] { SelectionVersion, rows.Select(row => new object[]
            {
                PlanSlotRequest.Project(row).Kind, row.Slot, row.TypeId, choices.GetValueOrDefault(row.TypeId) ?? [],
            }) });

    private static string ProfileHash(string mode, SkillProfile profile)
        => Hash(new object[]
        {
            mode, profile.DefaultLevel,
            profile.Levels.OrderBy(level => level.Key).Select(level => new[] { level.Key, level.Value }),
        });

    private object AnalyzeDraft(AdmittedDraft draft)
    {
        var result = plan.Analyze(draft.Rows, draft.Profile, draft.Focus, draft.Choices);
        return new AnalysisResponse(draft.Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256,
            "independentPilotPlanStatic", draft.PlanHash, new { mode = draft.Mode, draft.ProfileHash },
            result.Coverage, result.PrerequisiteStatus, result.Prerequisites.Select(r => new
            {
                item = PlanSlotRequest.Project(r.Item), r.SkillTypeId, r.RequiredLevel, r.ActualLevel, r.Met,
            }), result.Issues, result.Selected is { } focus ? new
            {
                item = PlanSlotRequest.Project(focus.Item), focus.UnavailableReason, focus.Readings,
            } : null, draft.BoosterEffects);
    }

    internal sealed record AdmittedDraft(string Version, IReadOnlyList<PilotPlanSlot> Rows, string Mode,
        SkillProfile Profile, PilotPlanSlot? Focus, string PlanHash, string ProfileHash,
        IReadOnlyDictionary<int, int[]>? Choices, IReadOnlyList<BoosterEffects>? BoosterEffects);

    private sealed record AnalysisResponse(string SchemaVersion, string EngineVersion, int DataBuild,
        string DataSourceSha256, string Scope, string PlanHash, object Pilot, PilotPlanCoverage Coverage,
        string PrerequisiteStatus, IEnumerable<object> Prerequisites, IReadOnlyList<FitIssue> Issues,
        object? Selected, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<BoosterEffects>? BoosterEffects);

    private static void CheckCount(int count)
    {
        if (count > MaxItems) throw RpcFault.InvalidParams($"At most {MaxItems} plan items are allowed.");
    }

    private static RpcFault NullItem() => RpcFault.InvalidParams("Plan items cannot contain null.");

    private void CheckPilot(string mode, SkillProfile profile)
    {
        if (mode is not ("profile" or "untrained"))
            throw RpcFault.InvalidParams("pilotMode must be profile or untrained.");
        if (profile.Levels.Count > MaxLevels)
            throw RpcFault.InvalidParams($"At most {MaxLevels} explicit skill levels are allowed.");
        if (mode == "untrained" && (profile.DefaultLevel != 0 || profile.Levels.Count != 0))
            throw RpcFault.InvalidParams("Untrained mode requires defaultLevel 0 and no explicit levels.");
        CheckLevel(profile.DefaultLevel);
        foreach (var (id, level) in profile.Levels)
        {
            if (!data.TryGetType(id, out var type) || type.CategoryId != 16)
                throw RpcFault.InvalidParams($"Expected an existing skill typeId, got {id}.");
            CheckLevel(level);
        }
    }

    private static void CheckLevel(int level)
    {
        if (level is < 0 or > 5) throw RpcFault.InvalidParams("Skill levels must be between 0 and 5.");
    }

    private static string Hash<T>(T input)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input)));
}
