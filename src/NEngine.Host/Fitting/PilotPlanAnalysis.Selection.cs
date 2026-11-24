using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record PilotPlanItemRequest(string Kind, int Slot, int TypeId)
{
    [DisallowNull, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? EnabledSideEffects { get; init; }

    internal PilotPlanSlot Admit() => new PlanSlotRequest(Kind, Slot, TypeId).Admit();

    internal int[] AdmitEffects()
    {
        if (Kind == "implant" && EnabledSideEffects is not null)
            throw RpcFault.InvalidParams("Only booster rows can carry enabledSideEffects.");
        var ids = EnabledSideEffects ?? [];
        if (ids.Count > 32 || ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Count)
            throw RpcFault.InvalidParams("Use at most 32 unique positive effect IDs per booster.");
        return ids.Order().ToArray();
    }
}

public sealed record PilotPlanSelectionRequest(string SchemaVersion, IReadOnlyList<PilotPlanItemRequest> Items,
    string PilotMode, SkillProfile Profile, PlanSlotRequest? Selected = null);

internal sealed partial class PilotPlanAnalysis
{
    public const string SelectionVersion = "pilot-plan-v2";

    internal sealed record BoosterEffects(PlanSlotRequest Item, string Status, string? UnavailableReason,
        IReadOnlyList<SelectableEffect> Effects);

    internal sealed record SelectableEffect(int EffectId, string DisplayName, int ChanceAttributeId, bool Enabled);

    private object AnalyzeSelection(PilotPlanSelectionRequest request)
        => AnalyzeDraft(AdmitSelection(request));

    internal AdmittedDraft AdmitSelection(PilotPlanSelectionRequest request)
    {
        if (request.SchemaVersion != SelectionVersion)
            throw RpcFault.InvalidParams($"Expected schemaVersion {SelectionVersion}.");
        CheckPilot(request.PilotMode, request.Profile);
        CheckCount(request.Items.Count);
        var rows = new List<PilotPlanSlot>();
        var choices = new Dictionary<int, int[]>();
        foreach (var entry in request.Items)
        {
            var item = entry ?? throw NullItem();
            var row = item.Admit();
            var ids = item.AdmitEffects();
            if (row.Kind == PilotPlanKind.Booster && !choices.TryAdd(row.TypeId, ids))
                throw RpcFault.InvalidParams("Duplicate plan typeId.");
            rows.Add(row);
        }
        var ordered = OrderRows(rows);
        var focus = AdmitFocus(request.Selected, ordered);
        var effects = DescribeEffects(ordered, choices);
        return new(SelectionVersion, ordered, request.PilotMode, request.Profile, focus, PlanHash(ordered, choices),
            ProfileHash(request.PilotMode, request.Profile), choices, effects);
    }

    private List<BoosterEffects> DescribeEffects(IReadOnlyList<PilotPlanSlot> rows,
        IReadOnlyDictionary<int, int[]> choices)
    {
        var result = new List<BoosterEffects>();
        foreach (var row in rows)
        {
            if (row.Kind != PilotPlanKind.Booster) continue;
            var catalog = PilotPlanBoosterEffects.Describe(data, row.Slot, row.TypeId);
            var enabled = choices[row.TypeId];
            if (enabled.Any(id => !catalog.Effects.Any(effect => effect.EffectId == id)))
                throw RpcFault.InvalidParams(
                    $"enabledSideEffects must belong to booster {row.TypeId} in slot {row.Slot}.");
            var effects = catalog.Effects.Select(e => new SelectableEffect(e.EffectId, e.DisplayName,
                e.ChanceAttributeId, Array.BinarySearch(enabled, e.EffectId) >= 0)).ToArray();
            var status = catalog.UnavailableReason is null ? "available" : "unavailable";
            result.Add(new(PlanSlotRequest.Project(row), status, catalog.UnavailableReason, effects));
        }
        return result;
    }
}
