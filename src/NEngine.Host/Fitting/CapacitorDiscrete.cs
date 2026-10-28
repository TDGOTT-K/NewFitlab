using System.Text.Json;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record CapacitorDiscreteRequest(string SchemaVersion, FitEvalRequest Fit);
public sealed record CapacitorDiscreteUnits(string Capacity, string Recharge, string RawCycle,
    string GroupPeriod, string Cost, string Time, string StableState);
public sealed record CapacitorDiscreteOutcome(string Termination, bool? ModelStable, double? ModelStablePercent,
    double? DepletionTimeSeconds, double? FirstUnaffordablePulseSeconds, double SimulatedSeconds,
    int ProcessedGroupPulses, double? LowWatermarkGj, double? HighWatermarkGj);
public sealed record CapacitorDiscreteResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Scope, string Model, string StartingCapacityPolicy, string PhasePolicy,
    string AttributePolicy, int HorizonSeconds, int MaximumGroupPulses, double RepeatPrecisionGj,
    CapacitorDiscreteUnits Units, bool Complete, double? CapacityGj, double? RechargeSeconds,
    CapacitorDiscreteOutcome Outcome, IReadOnlyList<FitDiscreteCapacitorSource> Sources,
    IReadOnlyList<FitIssue> Issues, IReadOnlyList<string> UnavailableReasons);

/// <summary>Additive projection of the admitted discrete own-load profile; no domain arithmetic here.</summary>
public sealed class CapacitorDiscrete(FittingSession session)
{
    public const string Version = "capacitor-discrete-v1";

    public CapacitorDiscreteResponse Project(CapacitorDiscreteRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var result = session.EvaluateFit(input, out var compiled);
        foreach (var issue in result.Issues)
            if (issue.Severity == IssueSeverity.Error)
                throw RpcFault.InvalidParams($"Fit admission failed: {issue.Code} at {issue.Path}.");
        var discrete = FitCapacitorDiscrete.Compute(compiled, result);
        return Project(discrete, result);
    }

    internal CapacitorDiscreteResponse Project(FitDiscreteCapacitorResult discrete, FitResult result)
    {
        var model = discrete.Outcome;
        var outcome = new CapacitorDiscreteOutcome(Name(model.Termination), model.ModelStable,
            model.ModelStablePercent, model.DepletionTimeSeconds, model.FirstUnaffordablePulseSeconds,
            model.SimulatedSeconds, model.ProcessedGroupPulses, model.LowWatermarkGj, model.HighWatermarkGj);
        var reasons = new List<string>();
        foreach (var reason in discrete.UnavailableReasons)
            reasons.Add($"{reason.Path ?? "fit"}: {Name(reason.Reason)}");
        return new(Version, FitEvalContract.EngineVersion, session.Data.Build, session.Data.SourceSha256,
            "unchargedOwnModuleLoad", "pyfaOwnLoad6h", "full", "identicalNonTurretGroupsStaggered",
            "frozenFinalAttributesNoHeatEvolution", FitCapacitorDiscrete.HorizonSeconds,
            FitCapacitorDiscrete.MaximumGroupPulses, 0.1,
            new("GJ", "s", "ms", "ms", "GJ/activation", "s", "%"), discrete.Complete,
            discrete.CapacityGj, discrete.RechargeSeconds, outcome, discrete.Sources, result.Issues, reasons);
    }

    private static string Name<T>(T value) where T : struct, Enum
        => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
