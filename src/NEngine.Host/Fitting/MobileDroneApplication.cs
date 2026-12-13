using System.Globalization;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record MobileDroneApplicationRequest(string SchemaVersion, FitEvalRequest Fit,
    string DronePath, string GraphMode, MobileDroneAttacker Attacker, MobileDroneTarget Target);
public sealed record MobileDroneApplicationUnits(string Distance, string Speed, string Angle, string AngularSpeed,
    string Cycle, string Bandwidth, string Damage, string Rate);
public sealed record MobileDroneApplicationResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Scope, string CyclePolicy, string GeometryConvention, string QuantityPolicy,
    string ReferenceRevision, IReadOnlyList<string> Assumptions, MobileDroneApplicationUnits Units,
    string DronePath, string GraphMode, MobileDroneAttacker Attacker, MobileDroneTarget Target,
    string Status, string? UnavailableReason, SentryApplicationSource? Source, SentryFinalAttributes? Attributes,
    string? Branch, MobileDroneGeometry? Geometry, double? RangeFactor, double? TrackingFactor,
    double? HitProbability, double? MeanDamageMultiplier, SentryOutput? PerUnit, SentryOutput? SelectedStack,
    IReadOnlyList<FitIssue> Issues);

/// <summary>Explicit opt-in static graph assumptions; ordinary fit admission remains authoritative.</summary>
public sealed class MobileDroneApplication(FittingSession session)
{
    public const string Version = "mobile-drone-application-v1";

    public MobileDroneApplicationResponse Project(MobileDroneApplicationRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        var mode = request.GraphMode switch
        {
            "auto" => MobileDroneGraphMode.Auto,
            "followAttacker" => MobileDroneGraphMode.FollowAttacker,
            "followTarget" => MobileDroneGraphMode.FollowTarget,
            _ => throw RpcFault.InvalidParams("graphMode must be auto, followAttacker or followTarget."),
        };
        var target = request.Target;
        var attacker = request.Attacker;
        if (!double.IsFinite(target.SignatureRadiusMeters) || target.SignatureRadiusMeters <= 0
            || !Nonnegative(target.RangeMeters) || !Nonnegative(target.SpeedMetersPerSecond)
            || !Nonnegative(target.RadiusMeters) || !Nonnegative(attacker.SpeedMetersPerSecond)
            || !Angle(target.AngleDegrees) || !Angle(attacker.AngleDegrees))
            throw RpcFault.InvalidParams("Finite positive signature, nonnegative distance/speed, angles in [0,360].");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var selected = false;
        foreach (var drone in input.Drones)
            if (drone.Index >= 0 && "drone:" + drone.Index.ToString(CultureInfo.InvariantCulture) == request.DronePath)
                selected = true;
        if (!selected) throw RpcFault.InvalidParams("dronePath must select a drone in fit.drones.");
        var result = session.EvaluateFit(input, out var compiled);
        var projection = FitMobileDroneApplication.Compute(compiled, result, request.DronePath, mode, attacker, target);
        var status = projection.Status.ToString();
        status = char.ToLowerInvariant(status[0]) + status[1..];
        return new(Version, FitEvalContract.EngineVersion, session.Data.Build, session.Data.SourceSha256,
            "selectedConventionalMobileDroneBeforeResistances", "initialCycleIgnoreReload",
            "targetPositiveXSurfaceRangeAnglesFromPositiveXTowardsPositiveY", "fitOrderFinalCountAndBandwidth",
            TurretApplication.ReferenceRevision,
            ["statisticalMeanNotSampledOrGuaranteed", "lockAndDroneControlRangeAvailable",
                "explicitPyfaGraphModeNotDroneAi", "catchUpBranchAssumesHitProbabilityOne",
                "otherwiseCarrierCentreSpeedCappedByFinalDroneVelocity", "notSustainableOrWholeFitDps",
                "noResistancesFlightOrbitLaunchRecallOrRuntimeSimulation"],
            new("m", "m/s", "deg", "rad/s", "s", "Mbit/s", "HP", "HP/s"), request.DronePath,
            request.GraphMode, attacker, target, status, projection.UnavailableReason, projection.Source,
            projection.Attributes, projection.Branch, projection.Geometry, projection.RangeFactor,
            projection.TrackingFactor, projection.HitProbability, projection.MeanDamageMultiplier,
            projection.PerUnit, projection.SelectedStack, result.Issues);
    }

    private static bool Nonnegative(double value) => double.IsFinite(value) && value >= 0;
    private static bool Angle(double value) => double.IsFinite(value) && value >= 0 && value <= 360;
}
