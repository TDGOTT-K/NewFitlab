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
        var usage = FitCapacitorUsage.Compute(compiled, result);
        return Project(usage, result);
    }

    internal CapacitorUsageResponse Project(FitCapacitorResult usage, FitResult result)
    {
        var rows = new List<CapacitorUsageModule>();
        var reasons = new List<string>();
        foreach (var issue in result.Issues)
            if (issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                reasons.Add($"{issue.Code} at {issue.Path}: {issue.Message}");
        foreach (var module in usage.Modules)
        {
            var row = ProjectModule(module);
            rows.Add(row);
            if (row.UnavailableReason is { } reason) reasons.Add($"{row.Path}: {reason}");
        }
        if (!double.IsFinite(usage.KnownOwnUsageSubtotalGjPerSecond))
            throw new RpcFault(-32000, "Non-finite own capacitor usage subtotal.");
        return new(Version, FitEvalContract.EngineVersion, session.Data.Build, session.Data.SourceSha256,
            Scope, CyclePolicy, ActivationAssumption, new("GJ/activation", "s/activation", "GJ/s"),
            usage.Complete, usage.TotalOwnUsageGjPerSecond, usage.KnownOwnUsageSubtotalGjPerSecond,
            rows, result.Issues, reasons);
    }

    private static CapacitorUsageModule ProjectModule(FitCapacitorModule module)
    {
        var status = module.Status switch
        {
            CapacitorUsageStatus.Inactive => "inactive",
            CapacitorUsageStatus.ReceiptExcluded => "receiptExcluded",
            CapacitorUsageStatus.Available => "available",
            CapacitorUsageStatus.Unavailable => "unavailable",
            _ => throw new InvalidOperationException("Unknown capacitor usage status.")
        };
        var reason = module.UnavailableReason switch
        {
            null => null,
            CapacitorUsageUnavailable.AmbiguousOrMissingDefaultEffect => "ambiguousOrMissingDefaultEffect",
            CapacitorUsageUnavailable.UnsupportedActivationEffect => "unsupportedActivationEffect",
            CapacitorUsageUnavailable.MultipleDischargeEffects => "multipleDischargeEffects",
            CapacitorUsageUnavailable.ActivationRequiresSelectedCharge => "activationRequiresSelectedCharge",
            CapacitorUsageUnavailable.MissingActivationAttributeMetadata => "missingActivationAttributeMetadata",
            CapacitorUsageUnavailable.MissingFinalActivationAttribute => "missingFinalActivationAttribute",
            CapacitorUsageUnavailable.UnsupportedReactivationDelay => "unsupportedReactivationDelay",
            CapacitorUsageUnavailable.UnsupportedActivationUnits => "unsupportedActivationUnits",
            CapacitorUsageUnavailable.InvalidFinalActivationValue => "invalidFinalActivationValue",
            _ => throw new InvalidOperationException("Unknown capacitor usage availability.")
        };
        var source = module.Source is { } s
            ? new CapacitorUsageSource(s.EffectId, s.DischargeAttributeId, s.DurationAttributeId) : null;
        return new(module.Path, module.TypeId, module.State, status, source, module.CostGjPerActivation,
            module.CycleSeconds, module.OwnUsageGjPerSecond, reason);
    }
}
