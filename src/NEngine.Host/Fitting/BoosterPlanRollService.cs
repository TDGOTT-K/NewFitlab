using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

internal sealed record BoosterPlanRollRequest(string SchemaVersion, JsonElement Plan, BoosterPlanData ExpectedData,
    PlanSlotRequest? Target = null, long? Seed = null);

internal sealed record BoosterPlanVerifyRequest(string SchemaVersion, BoosterPlanReceipt Receipt,
    JsonElement? CurrentPlan = null);

internal sealed class BoosterPlanRollService(StaticData data, PilotPlanAnalysis plans)
{
    private const string Version = BoosterPlanReceipt.Version;
    private readonly BoosterPlanData loadedData = new(data.Build, data.SourceSha256);
    private readonly PilotPlan projection = new(data);

    internal object Roll(BoosterPlanRollRequest request)
    {
        CheckVersion(request.SchemaVersion);
        request.ExpectedData.Validate();
        if (request.ExpectedData != loadedData)
            return new { schemaVersion = Version, status = "stale", reason = "dataMismatch", loadedData };
        var draft = Admit(request.Plan);
        var result = Replay(draft, request.Target, BoosterPlanReceipt.Seed(request.Seed), out var reason);
        if (result is null)
            return new { schemaVersion = Version, status = "unsupported", reason, loadedData };
        return new
        {
            schemaVersion = Version, status = "rolled", result.Receipt, result.ResultPlan, result.PrerequisiteStatus,
        };
    }

    internal object Verify(BoosterPlanVerifyRequest request)
    {
        CheckVersion(request.SchemaVersion);
        var receipt = request.Receipt;
        if (!BoosterPlanReceipt.IsDigest(receipt.ReceiptHash))
            throw RpcFault.InvalidParams("Expected a lowercase SHA-256 receiptHash.");

        object Result(string status, string? reason, string currentPlanMatch = "notChecked")
            => new { schemaVersion = Version, status, reason, receipt.ReceiptHash, currentPlanMatch, loadedData };

        if (receipt.StaleReason(loadedData) is { } stale) return Result("stale", stale);
        var payload = receipt.Payload;
        var frozen = Admit(payload.Plan);
        if (!receipt.HasValidShape() || receipt.ReceiptHash != BoosterPlanReceipt.Hash(payload))
            return Result("invalid", "receiptMismatch");
        var expected = Replay(frozen, payload.Target, payload.Seed, out var reason);
        if (expected is null) return Result("unsupported", reason);
        if (expected.Receipt.ReceiptHash != receipt.ReceiptHash) return Result("invalid", "receiptMismatch");

        if (request.CurrentPlan is not { } current) return Result("verified", null, "notProvided");
        var draft = Admit(current);
        var matches = draft.PlanHash == payload.ResultPlanHash && draft.ProfileHash == payload.ProfileHash;
        return Result("verified", null, matches ? "matches" : "differs");
    }

    private PilotPlanAnalysis.AdmittedDraft Admit(JsonElement input)
    {
        var request = CharacterSkillContract.Read<PilotPlanSelectionRequest>(input);
        if (input.TryGetProperty("selected", out _))
            throw RpcFault.InvalidParams("Omit selected in captured plans. Use target to roll one booster.");
        return plans.AdmitSelection(request);
    }

    private ReplayResult? Replay(PilotPlanAnalysis.AdmittedDraft draft, PlanSlotRequest? target, long seed,
        out string? reason)
    {
        var focus = target?.Admit();
        if (focus is not null && (focus.Kind != PilotPlanKind.Booster || !draft.Rows.Contains(focus)))
            throw RpcFault.InvalidParams("Target must match a captured booster kind, slot and typeId.");

        var boosters = draft.BoosterEffects!;
        if (boosters.Count == 0)
        {
            reason = "noBooster";
            return null;
        }
        var unselected = boosters.ToDictionary(booster => booster.Item.TypeId, _ => Array.Empty<int>());
        var full = projection.Analyze(draft.Rows, draft.Profile, null, unselected);
        if (full.Coverage.AdmittedSlots != draft.Rows.Count)
        {
            reason = "planNotAdmitted";
            return null;
        }

        var roster = focus is null ? draft.Rows
            : draft.Rows.Where(row => row.Kind == PilotPlanKind.Implant || row == focus).ToArray();
        var doses = new List<BoosterDose>();
        var applied = new Dictionary<int, int[]>();
        foreach (var booster in boosters)
        {
            if (target is not null && booster.Item != target) continue;
            var dose = Assess(roster, draft.Profile, booster, unselected, seed);
            if (dose is null)
            {
                reason = "projectionUnavailable";
                return null;
            }
            doses.Add(dose);
            applied.Add(booster.Item.TypeId, dose.Rolls.Where(roll => roll.Applied).Select(roll => roll.EffectId)
                .ToArray());
        }

        var frozen = PlanItems(draft, draft.Choices!);
        var resultItems = PlanItems(draft, applied);
        var result = plans.AdmitSelection(new(draft.Version, resultItems, draft.Mode, draft.Profile));
        var frozenPlan = PlanWire(draft, frozen);
        var payload = new BoosterPlanReceiptPayload(loadedData, BoosterPlanReceipt.RuleVersion,
            BoosterPlanReceipt.RandomVersion, FittingOutputJson.Element(frozenPlan), target, seed, draft.PlanHash,
            result.PlanHash, draft.ProfileHash, doses);
        reason = null;
        var receipt = new BoosterPlanReceipt(payload, BoosterPlanReceipt.Hash(payload));
        return new(receipt, PlanWire(draft, resultItems), full.PrerequisiteStatus);
    }

    private BoosterDose? Assess(IReadOnlyList<PilotPlanSlot> roster, SkillProfile profile,
        PilotPlanAnalysis.BoosterEffects booster, IReadOnlyDictionary<int, int[]> unselected, long seed)
    {
        const int durationAttribute = 330;
        if (booster.UnavailableReason is not null || booster.Effects.Count > 32
            || !data.TryGetAttribute(durationAttribute, out var durationDefinition) || durationDefinition.UnitId != 101)
            return null;

        // The roll graph uses unselected targets, as in the frozen pilot-only reference.
        var settled = projection.Analyze(roster, profile, booster.Item.Admit(), unselected);
        var readings = settled.Selected!.Readings;
        if (!readings.TryGetValue(durationAttribute, out var duration) || duration.Value is not > 0
            || !double.IsFinite(duration.Value.Value))
            return null;

        var rolls = new List<BoosterEffectRoll>();
        foreach (var effect in booster.Effects)
        {
            if (!readings.TryGetValue(effect.ChanceAttributeId, out var chance)
                || chance.Value is not (>= 0 and <= 1))
                return null;
            rolls.Add(BoosterPlanReceipt.Sample(seed, booster.Item, effect.EffectId, chance.Value.Value));
        }
        return new(booster.Item, duration.Value.Value / 1000, rolls);
    }

    private static PilotPlanItemRequest[] PlanItems(PilotPlanAnalysis.AdmittedDraft draft,
        IReadOnlyDictionary<int, int[]> replacements)
        => draft.Rows.Select(row =>
        {
            var item = PlanSlotRequest.Project(row);
            var output = new PilotPlanItemRequest(item.Kind, item.Slot, item.TypeId);
            return row.Kind == PilotPlanKind.Implant ? output : output with
            {
                EnabledSideEffects = replacements.GetValueOrDefault(row.TypeId) ?? draft.Choices![row.TypeId],
            };
        }).ToArray();

    private static object PlanWire(PilotPlanAnalysis.AdmittedDraft draft, PilotPlanItemRequest[] items)
        => new { schemaVersion = draft.Version, items, pilotMode = draft.Mode, draft.Profile };

    private static void CheckVersion(string version)
    {
        if (version != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
    }

    private sealed record ReplayResult(BoosterPlanReceipt Receipt, object ResultPlan, string PrerequisiteStatus);
}
