using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record MissileApplicationTargetRequest(double SignatureRadiusMeters, double SpeedMetersPerSecond);
public sealed record MissileApplicationRequest(string SchemaVersion, FitEvalRequest Fit, string ModulePath,
    MissileApplicationTargetRequest Target);
public sealed record MissileApplicationSource(string ModulePath, int ModuleTypeId, ModuleState State,
    string? ChargePath, int? ChargeTypeId);
public sealed record MissileApplicationUnits(string Radius, string Speed, string BaseVolley, string AppliedVolley,
    string Cycle, string AppliedRate);
public sealed record MissileApplicationResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Scope, string Assumption, string CyclePolicy,
    MissileApplicationSource? Source, MissileApplicationTargetRequest Target, MissileApplicationUnits Units,
    string Status, string? Reason, FitMissileApplicationValues? Values, IReadOnlyList<FitIssue> Issues);

/// <summary>Versioned successful-impact missile projection. No target, no application result.</summary>
public sealed class MissileApplication(FittingSession session)
{
    public const string Version = "missile-application-v1";
    public const string RocketVersion = "missile-application-v2";
    public const string HeavyVersion = "missile-application-v3";
    public const string HeavyAssaultVersion = "missile-application-v4";
    public const string CruiseVersion = "missile-application-v5";
    public const string TorpedoVersion = "missile-application-v6";
    public const string RapidVersion = "missile-application-v7";
    public const string AdvancedLightVersion = "missile-application-v8";
    public const string AutoTargetingLightVersion = "missile-application-v9";
    public const string AutoTargetingHeavyVersion = "missile-application-v10";
    public const string AutoTargetingCruiseVersion = "missile-application-v11";
    public const string RapidAutoTargetingLightVersion = "missile-application-v12";
    public const string RapidAutoTargetingHeavyVersion = "missile-application-v13";

    public MissileApplicationResponse Project(MissileApplicationRequest request)
    {
        if (request.SchemaVersion is not
            (Version or RocketVersion or HeavyVersion or HeavyAssaultVersion or CruiseVersion or TorpedoVersion
                or RapidVersion or AdvancedLightVersion or AutoTargetingLightVersion or AutoTargetingHeavyVersion
                or AutoTargetingCruiseVersion or RapidAutoTargetingLightVersion or RapidAutoTargetingHeavyVersion))
            throw RpcFault.InvalidParams(
                $"Expected schemaVersion {Version}, {RocketVersion}, {HeavyVersion}, {HeavyAssaultVersion}"
                + $", {CruiseVersion}, {TorpedoVersion}, {RapidVersion}, {AdvancedLightVersion}"
                + $", {AutoTargetingLightVersion}, {AutoTargetingHeavyVersion}, {AutoTargetingCruiseVersion}"
                + $", {RapidAutoTargetingLightVersion} or {RapidAutoTargetingHeavyVersion}.");
        var target = request.Target;
        if (!double.IsFinite(target.SignatureRadiusMeters) || target.SignatureRadiusMeters <= 0
            || !double.IsFinite(target.SpeedMetersPerSecond) || target.SpeedMetersPerSecond < 0)
            throw RpcFault.InvalidParams("Target requires positive signature radius and nonnegative absolute speed.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        FitEvaluator.RequireSelectedInputModule(input, request.ModulePath);
        var result = session.EvaluateFit(input, out var compiled);
        FitItem? selected = null;
        foreach (var item in compiled.Items)
            if (item.Kind == ItemKind.Module && item.Path == request.ModulePath) { selected = item; break; }
        if (selected is not { } source)
            return Response(request, result, null, "unavailable", "notAdmitted", null);
        var charge = source.Other >= 0 ? compiled.Items[source.Other] : null;
        var conditions = new MissileApplicationTarget(target.SignatureRadiusMeters, target.SpeedMetersPerSecond);
        var application = request.SchemaVersion switch
        {
            RapidAutoTargetingHeavyVersion => FitMissileApplication.ComputeWithRapidAutoTargetingHeavyMissiles(
                compiled, result, source, conditions),
            RapidAutoTargetingLightVersion => FitMissileApplication.ComputeWithRapidAutoTargetingLightMissiles(
                compiled, result, source, conditions),
            AutoTargetingCruiseVersion => FitMissileApplication.ComputeWithAutoTargetingCruiseMissiles(
                compiled, result, source, conditions),
            AutoTargetingHeavyVersion => FitMissileApplication.ComputeWithAutoTargetingHeavyMissiles(
                compiled, result, source, conditions),
            AutoTargetingLightVersion => FitMissileApplication.ComputeWithAutoTargetingLightMissiles(
                compiled, result, source, conditions),
            AdvancedLightVersion => FitMissileApplication.ComputeWithAdvancedLightMissiles(
                compiled, result, source, conditions),
            RapidVersion => FitMissileApplication.ComputeWithRapidMissiles(compiled, result, source, conditions),
            TorpedoVersion => FitMissileApplication.ComputeWithTorpedoes(compiled, result, source, conditions),
            CruiseVersion => FitMissileApplication.ComputeWithCruiseMissiles(compiled, result, source, conditions),
            HeavyAssaultVersion => FitMissileApplication.ComputeWithHeavyAssaultMissiles(
                compiled, result, source, conditions),
            HeavyVersion => FitMissileApplication.ComputeWithHeavyMissiles(compiled, result, source, conditions),
            RocketVersion => FitMissileApplication.ComputeWithRockets(compiled, result, source, conditions),
            _ => FitMissileApplication.Compute(compiled, result, source, conditions),
        };
        var status = application.Status switch
        {
            MissileApplicationStatus.Available => "available",
            MissileApplicationStatus.Unsupported => "unsupported",
            MissileApplicationStatus.Unavailable => "unavailable",
            _ => throw new InvalidOperationException("Unknown missile application status.")
        };
        var reason = application.Reason switch
        {
            null => null,
            MissileApplicationReason.UnsupportedSourceFamily => "unsupportedSourceFamily",
            MissileApplicationReason.InactiveSource => "inactiveSource",
            MissileApplicationReason.UnloadedSource => "unloadedSource",
            MissileApplicationReason.UnsupportedFitAttributes => "unsupportedFitAttributes",
            MissileApplicationReason.MissingFinalSourceAttribute => "missingFinalSourceAttribute",
            MissileApplicationReason.InvalidFinalSourceValue => "invalidFinalSourceValue",
            _ => throw new InvalidOperationException("Unknown missile application availability.")
        };
        return Response(request, result,
            new(source.Path!, source.TypeId, source.State, charge?.Path, charge?.TypeId),
            status, reason, application.Values);
    }

    private MissileApplicationResponse Response(MissileApplicationRequest request, FitResult result,
        MissileApplicationSource? source, string status, string? reason, FitMissileApplicationValues? values)
        => new(request.SchemaVersion, FitEvalContract.EngineVersion, session.Data.Build, session.Data.SourceSha256,
            request.SchemaVersion == Version ? "selectedLightMissileSource" : "selectedConventionalMissileSource",
            "successfulImpactBeforeResistances", "initialCycleIgnoreReload",
            source, request.Target,
            new("m", "m/s", "HP/launch", "HP/impact", "s/launch", "HP/s"),
            status, reason, values, result.Issues);
}
