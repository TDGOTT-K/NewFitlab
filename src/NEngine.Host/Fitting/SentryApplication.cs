using System.Globalization;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record SentryApplicationRequest(string SchemaVersion, FitEvalRequest Fit,
    string DronePath, SentryTarget Target);
public sealed record SentryApplicationUnits(string Distance, string Speed, string AngularSpeed,
    string Cycle, string Bandwidth, string Damage, string Rate);
public sealed record SentryApplicationResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Scope, string CyclePolicy, string GeometryConvention, string QuantityPolicy,
    string ReferenceRevision, IReadOnlyList<string> Assumptions, SentryApplicationUnits Units,
    string DronePath, SentryTarget Target, string Status, string? UnavailableReason,
    SentryApplicationSource? Source, SentryFinalAttributes? Attributes, SentryGeometry? Geometry,
    double? RangeFactor, double? TrackingFactor, double? HitProbability, double? MeanDamageMultiplier,
    SentryOutput? PerUnit, SentryOutput? SelectedStack, IReadOnlyList<FitIssue> Issues);

/// <summary>Opt-in native stationary sentry projection, retaining ordinary admission and fit issues.</summary>
public sealed class SentryApplication(FittingSession session)
{
    public const string Version = "sentry-application-v1";

    public SentryApplicationResponse Project(SentryApplicationRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        var target = request.Target;
        if (!double.IsFinite(target.SignatureRadiusMeters) || target.SignatureRadiusMeters <= 0
            || !double.IsFinite(target.RangeMeters) || target.RangeMeters < 0
            || !double.IsFinite(target.TransverseSpeedMetersPerSecond) || target.TransverseSpeedMetersPerSecond < 0
            || !double.IsFinite(target.RadiusMeters) || target.RadiusMeters < 0)
            throw RpcFault.InvalidParams(
                "Target requires finite positive signature and nonnegative range/speed/radius.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var selected = false;
        foreach (var drone in input.Drones)
            if (drone.Index >= 0 && "drone:" + drone.Index.ToString(CultureInfo.InvariantCulture) == request.DronePath)
                selected = true;
        if (!selected) throw RpcFault.InvalidParams("dronePath must select a drone in fit.drones.");
        var result = session.EvaluateFit(input, out var compiled);
        var projection = FitSentryApplication.Compute(compiled, result, request.DronePath, target);
        var status = projection.Status.ToString();
        status = char.ToLowerInvariant(status[0]) + status[1..];
        return new(Version, FitEvalContract.EngineVersion, session.Data.Build, session.Data.SourceSha256,
            "selectedConventionalSentryBeforeResistances", "initialCycleIgnoreReload",
            "stationaryCarrierCentreTransverseTarget", "fitOrderFinalCountAndBandwidth",
            TurretApplication.ReferenceRevision,
            ["statisticalMeanNotSampledOrGuaranteed", "lockAndDroneControlRangeAvailable",
                "sentryAtStationaryCarrierCentreTargetTransverse", "notSustainableOrWholeFitDps",
                "noResistancesFlightOrbitLaunchRecallOrRuntimeSimulation"],
            new("m", "m/s", "rad/s", "s", "Mbit/s", "HP", "HP/s"), request.DronePath, target, status,
            projection.UnavailableReason, projection.Source, projection.Attributes, projection.Geometry,
            projection.RangeFactor, projection.TrackingFactor, projection.HitProbability,
            projection.MeanDamageMultiplier, projection.PerUnit, projection.SelectedStack, result.Issues);
    }
}
