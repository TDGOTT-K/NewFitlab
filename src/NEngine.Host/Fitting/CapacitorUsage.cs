using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record CapacitorUsageRequest(string SchemaVersion, FitEvalRequest Fit);
public sealed record CapacitorUsageUnits(string Cost, string Cycle, string Rate);
public sealed record CapacitorUsageSource(int EffectId, int? DischargeAttributeId, int? DurationAttributeId);
public sealed record CapacitorUsageModule(string Path, int TypeId, ModuleState State, string Status,
    CapacitorUsageSource? Source, double? CostGjPerActivation, double? CycleSeconds,
    double? OwnUsageGjPerSecond, string? UnavailableReason);
public sealed record CapacitorUsageResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Scope, string CyclePolicy, string ActivationAssumption,
    CapacitorUsageUnits Units, bool Complete, double? TotalOwnUsageGjPerSecond,
    double KnownOwnUsageSubtotalGjPerSecond, IReadOnlyList<CapacitorUsageModule> Modules,
    IReadOnlyList<FitIssue> Issues, IReadOnlyList<string> UnavailableReasons);

/// <summary>Opt-in initial-cycle own payment, not net recharge, stability or a runtime simulation.</summary>
public sealed class CapacitorUsage(FittingSession session)
{
    public const string Version = "capacitor-usage-v1";
    public const string Scope = "ownModuleActivationOnly";
    public const string CyclePolicy = "initialCycleIgnoreReload";
    public const string ActivationAssumption = "successfulActivationWithSelectedCharge";

    public CapacitorUsageResponse Project(CapacitorUsageRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var result = session.EvaluateFit(input, out var compiled);
        foreach (var issue in result.Issues)
            if (issue.Severity == IssueSeverity.Error)
                throw RpcFault.InvalidParams($"Fit admission failed: {issue.Code} at {issue.Path}.");
        var rows = new List<CapacitorUsageModule>();
        var reasons = new List<string>();
        foreach (var issue in result.Issues)
            if (issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                reasons.Add($"{issue.Code} at {issue.Path}: {issue.Message}");
        double subtotal = 0;
        foreach (var item in compiled.Items)
        {
            if (item.Kind != ItemKind.Module) continue;
            var row = Module(item, result);
            rows.Add(row);
            if (row.UnavailableReason is { } reason) reasons.Add($"{item.Path}: {reason}");
            else subtotal += row.OwnUsageGjPerSecond!.Value;
        }
        if (!double.IsFinite(subtotal)) throw new RpcFault(-32000, "Non-finite own capacitor usage subtotal.");
        return new(Version, FitEvalContract.EngineVersion, session.Data.Build, session.Data.SourceSha256,
            Scope, CyclePolicy, ActivationAssumption, new("GJ/activation", "s/activation", "GJ/s"),
            reasons.Count == 0, reasons.Count == 0 ? subtotal : null, subtotal, rows, result.Issues, reasons);
    }

    private CapacitorUsageModule Module(FitItem item, FitResult result)
    {
        // The reference counts one default activation, not passive, online or overload modifier effects.
        var defaults = new List<EffectDef>();
        var discharges = new List<int>();
        foreach (var entry in session.Data.TypeEffects(session.Data.Type(item.TypeId)))
        {
            ref readonly var effect = ref session.Data.Effect(entry.EffectId);
            if (entry.IsDefault) defaults.Add(effect);
            if (effect.EffectId != 16 && (effect.Category is EffectCategory.Active
                or EffectCategory.Target or EffectCategory.Area) && effect.DischargeAttributeId >= 0)
                discharges.Add(effect.EffectId);
        }
        var selected = defaults.Count == 1 ? defaults[0] : (EffectDef?)null;
        var source = selected is { } e ? new CapacitorUsageSource(e.EffectId,
            e.DischargeAttributeId < 0 ? null : e.DischargeAttributeId,
            e.DurationAttributeId < 0 ? null : e.DurationAttributeId) : null;
        CapacitorUsageModule Row(string status, double? cost, double? cycle, double? rate, string? reason = null)
            => new(item.Path!, item.TypeId, item.State, status, source, cost, cycle, rate, reason);
        CapacitorUsageModule Unavailable(string reason) => Row("unavailable", null, null, null, reason);
        if (item.State < ModuleState.Active) return Row("inactive", null, null, 0);
        if (selected is not { } activation) return Unavailable("ambiguousOrMissingDefaultEffect");
        // Explicit receipt exclusion: legacy EveFitting skips effect48, Pyfa models it as cap added.
        // Neither the charge's injected amount nor any NOS/remote receipt is a negative own payment.
        if (activation.EffectId == 48) return Row("receiptExcluded", null, null, 0);
        if (!Supported(activation.EffectId)) return Unavailable("unsupportedActivationEffect");
        foreach (var effectId in discharges)
        {
            ref readonly var effect = ref session.Data.Effect(effectId);
            // SDE weapon types also carry nondefault activation metadata for the same cost/cycle.
            // The reference selects the default once; identical bindings are not separate payments.
            if (effect.DischargeAttributeId != activation.DischargeAttributeId
                || effect.DurationAttributeId != activation.DurationAttributeId)
                return Unavailable("multipleDischargeEffects");
        }
        if (activation.EffectId is 9 or 10 or 34 && item.Other < 0)
            return Unavailable("activationRequiresSelectedCharge");
        if (activation.DischargeAttributeId < 0 || activation.DurationAttributeId < 0)
            return Unavailable("missingActivationAttributeMetadata");
        var values = result.Items[item.Path!];
        // No attribute fallback: these are the actual final projected slots of this admitted compilation.
        if (!values.TryGetValue(activation.DischargeAttributeId, out var cost)
            || !values.TryGetValue(activation.DurationAttributeId, out var duration))
            return Unavailable("missingFinalActivationAttribute");
        // These effects have no native repeat delay. An explicit/fitted delay makes this slice unavailable.
        if (values.TryGetValue(669, out var delay) && delay != 0)
            return Unavailable("unsupportedReactivationDelay");
        if (!session.Data.TryGetAttribute(activation.DischargeAttributeId, out var costDef)
            || costDef.UnitId != 114 || !session.Data.TryGetAttribute(activation.DurationAttributeId, out var timeDef)
            || timeDef.UnitId != 101) return Unavailable("unsupportedActivationUnits");
        var seconds = duration / 1000;
        var rate = cost / seconds;
        if (!double.IsFinite(cost) || cost < 0 || !double.IsFinite(seconds) || seconds <= 0
            || !double.IsFinite(rate)) return Unavailable("invalidFinalActivationValue");
        return Row("available", cost, seconds, rate);
    }

    // Ordinary source-backed initial-cycle families. Special timing and charge-conditional families
    // stay unavailable; extending this list requires reference coverage, not effect-name heuristics.
    private static bool Supported(int effect)
        => effect is 4 or 9 or 10 or 27 or 34 or 6184 or 6197 or 6731;
}
