using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record CapacitorAverageRequest(string SchemaVersion, FitEvalRequest Fit);
public sealed record CapacitorAverageUnits(string Capacity, string Recharge, string Rate, string Fraction);
public sealed record CapacitorAverageUnavailableReason(string? Path, string Reason);
public sealed record CapacitorAverageResponse(string SchemaVersion, string Model, string CyclePolicy,
    string ActivationAssumption, string SupplyAssumption, CapacitorAverageUnits Units,
    CapacitorUsageResponse Usage, bool Complete, double? CapacityGj, double? RechargeSeconds,
    double? PeakRechargeGjPerSecond, double? PeakSurplusGjPerSecond, bool? StableFromFullInAverageModel,
    double? StableFraction, double? UnstableFraction,
    IReadOnlyList<CapacitorAverageUnavailableReason> UnavailableReasons);

/// <summary>Opt-in constant-load equilibrium. Default fit.evaluate still has no full cap.stability.</summary>
public sealed class CapacitorAverage(FittingSession session)
{
    public const string Version = "capacitor-average-v1";
    public const string Model = "constantOwnLoadNaturalRechargeNotDiscreteActivationGuarantee";
    public const string SupplyAssumption = "selectedChargeContinuouslyAvailableNoReload";

    public CapacitorAverageResponse Project(CapacitorAverageRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var result = session.EvaluateFit(input, out var compiled);
        foreach (var issue in result.Issues)
            if (issue.Severity == IssueSeverity.Error)
                throw RpcFault.InvalidParams($"Fit admission failed: {issue.Code} at {issue.Path}.");
        var usage = FitCapacitorUsage.Compute(compiled, result);
        var average = FitCapacitorAverage.Compute(compiled, result, usage);
        var reasons = new List<CapacitorAverageUnavailableReason>();
        foreach (var unavailable in average.Unavailable)
            reasons.Add(new(unavailable.Path, unavailable.Reason switch
            {
                CapacitorAverageUnavailable.OwnUsageIncomplete => "ownUsageIncomplete",
                CapacitorAverageUnavailable.ReceiptModelRequired => "receiptModelRequired",
                CapacitorAverageUnavailable.MissingHullAttribute => "missingHullAttribute",
                CapacitorAverageUnavailable.UnsupportedHullUnits => "unsupportedHullUnits",
                CapacitorAverageUnavailable.InvalidHullValue => "invalidHullValue",
                CapacitorAverageUnavailable.InvalidModelValue => "invalidModelValue",
                _ => throw new InvalidOperationException("Unknown average capacitor availability.")
            }));
        return new(Version, Model, CapacitorUsage.CyclePolicy, CapacitorUsage.ActivationAssumption,
            SupplyAssumption, new("GJ", "s", "GJ/s", "0..1"), new CapacitorUsage(session).Project(usage, result),
            average.Complete, average.CapacityGj, average.RechargeSeconds, average.PeakRechargeGjPerSecond,
            average.PeakSurplusGjPerSecond, average.StableFromFullInAverageModel, average.StableFraction,
            average.UnstableFraction, reasons);
    }
}
