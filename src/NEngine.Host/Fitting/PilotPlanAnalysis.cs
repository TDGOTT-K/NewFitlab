using System.Security.Cryptography;
using System.Text.Json;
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
internal sealed class PilotPlanAnalysis(StaticData data)
{
    public const string Version = "pilot-plan-v1";
    public const int MaxItems = 32, MaxLevels = 1000;
    private readonly PilotPlan plan = new(data);

    public object Analyze(PilotPlanRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        CheckPilot(request.PilotMode, request.Profile);
        if (request.Items.Count > MaxItems) throw RpcFault.InvalidParams($"At most {MaxItems} plan items are allowed.");
        var rows = request.Items.Select(row => row?.Admit()
            ?? throw RpcFault.InvalidParams("Plan items cannot contain null."))
            .OrderBy(row => row.Kind).ThenBy(row => row.Slot).ToArray();
        if (rows.Select(row => (row.Kind, row.Slot)).Distinct().Count() != rows.Length)
            throw RpcFault.InvalidParams("Duplicate plan kind and slot.");
        if (rows.Select(row => row.TypeId).Distinct().Count() != rows.Length)
            throw RpcFault.InvalidParams("Duplicate plan typeId.");
        var selected = request.Selected?.Admit();
        if (selected is not null && !rows.Contains(selected))
            throw RpcFault.InvalidParams("Selection must match a captured kind, slot and typeId.");

        var result = plan.Analyze(rows, request.Profile, selected);
        return new
        {
            schemaVersion = Version,
            engineVersion = FitEvalContract.EngineVersion,
            dataBuild = data.Build,
            dataSourceSha256 = data.SourceSha256,
            scope = "independentPilotPlanStatic",
            planHash = Hash(rows.Select(row => new object[]
                { PlanSlotRequest.Project(row).Kind, row.Slot, row.TypeId })),
            pilot = new { mode = request.PilotMode, profileHash = Hash(new object[]
            {
                request.PilotMode, request.Profile.DefaultLevel,
                request.Profile.Levels.OrderBy(level => level.Key).Select(level => new[] { level.Key, level.Value }),
            }) },
            result.Coverage,
            result.PrerequisiteStatus,
            prerequisites = result.Prerequisites.Select(r => new
            {
                item = PlanSlotRequest.Project(r.Item), r.SkillTypeId, r.RequiredLevel, r.ActualLevel, r.Met,
            }),
            result.Issues,
            selected = result.Selected is { } focus ? new
            {
                item = PlanSlotRequest.Project(focus.Item), focus.UnavailableReason, focus.Readings,
            } : null,
        };
    }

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
