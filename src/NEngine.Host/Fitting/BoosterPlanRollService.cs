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
        => plans.AdmitSelection(CharacterSkillContract.Read<PilotPlanSelectionRequest>(input));

    private ReplayResult? Replay(PilotPlanAnalysis.AdmittedDraft draft, PlanSlotRequest? target, long seed,
        out string? reason)
    {
        var targetSlot = target?.Admit();
        if (targetSlot is not null && (targetSlot.Kind != PilotPlanKind.Booster || !draft.Rows.Contains(targetSlot)))
            throw RpcFault.InvalidParams("Target must match a captured booster kind, slot and typeId.");

        var roll = projection.RollBoosters(draft.Rows, draft.Profile, targetSlot, (ulong)seed, out reason);
        if (roll is null) return null;
        var doses = roll.Doses.Select(dose => new BoosterDose(PlanSlotRequest.Project(dose.Item),
            dose.DurationSeconds, dose.Rolls.Select(effect => new BoosterEffectRoll(effect.EffectId,
                effect.Probability, effect.Sample, effect.Applied)).ToArray())).ToArray();
        var applied = roll.Doses.ToDictionary(dose => dose.Item.TypeId, dose => dose.AppliedEffectIds);

        var frozen = PlanItems(draft, draft.Choices!);
        var resultItems = PlanItems(draft, applied);
        var result = plans.AdmitSelection(new(draft.Version, resultItems, draft.Mode, draft.Profile));
        var frozenPlan = PlanWire(draft, frozen);
        var payload = new BoosterPlanReceiptPayload(loadedData, BoosterPlanReceipt.RuleVersion,
            BoosterPlanReceipt.RandomVersion, FittingOutputJson.Element(frozenPlan), target, seed, draft.PlanHash,
            result.PlanHash, draft.ProfileHash, doses);
        var receipt = new BoosterPlanReceipt(payload, BoosterPlanReceipt.Hash(payload));
        return new(receipt, PlanWire(draft, resultItems), roll.PrerequisiteStatus);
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
