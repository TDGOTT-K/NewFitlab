using System.Globalization;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record TurretApplicationRequest(string SchemaVersion, FitEvalRequest Fit,
    string ModulePath, TurretTarget Target);
public sealed record TurretApplicationUnits(string Distance, string AngularSpeed, string Cycle,
    string Damage, string Rate);
public sealed record TurretApplicationResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Scope, string CyclePolicy, string RangeConvention, string AngularConvention,
    string ReferenceRevision, IReadOnlyList<string> Assumptions, TurretApplicationUnits Units,
    string ModulePath, TurretTarget Target, string Status, string? UnavailableReason,
    TurretApplicationSource? Source, TurretFinalAttributes? Attributes, double? HitProbability,
    double? MeanDamageMultiplier, TurretDamage? ExpectedShot, TurretDamage? ExpectedHpPerSecond,
    IReadOnlyList<FitIssue> Issues);

/// <summary>Opt-in selected turret projection, preserving ordinary fitting and the projectile-only v1.</summary>
public sealed class TurretApplication(FittingSession session)
{
    public const string Version = "turret-application-v1";
    public const string HybridVersion = "turret-application-v2";
    public const string EnergyVersion = "turret-application-v3";
    public const string ReferenceRevision = "075d5c4585b48de6401cb52f74c679c6f994cf19";

    public TurretApplicationResponse Project(TurretApplicationRequest request)
    {
        var families = request.SchemaVersion switch
        {
            Version => TurretApplicationFamilies.Projectile,
            HybridVersion => TurretApplicationFamilies.ProjectileAndHybrid,
            EnergyVersion => TurretApplicationFamilies.Conventional,
            _ => throw RpcFault.InvalidParams($"Expected schemaVersion {Version}, {HybridVersion} or {EnergyVersion}."),
        };
        var target = request.Target;
        if (!double.IsFinite(target.SignatureRadiusMeters) || target.SignatureRadiusMeters <= 0
            || !double.IsFinite(target.RangeMeters) || target.RangeMeters < 0
            || !double.IsFinite(target.AngularSpeedRadPerSecond) || target.AngularSpeedRadPerSecond < 0)
            throw RpcFault.InvalidParams("Target requires finite positive signature and nonnegative range/angular.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var selected = false;
        foreach (var module in input.Modules)
        {
            var path = module.Rack.ToString().ToLowerInvariant() + ":"
                + module.Index.ToString(CultureInfo.InvariantCulture);
            if (module.Index >= 0 && path == request.ModulePath) selected = true;
        }
        if (!selected) throw RpcFault.InvalidParams("modulePath must select a module in fit.modules.");
        var result = session.EvaluateFit(input, out var compiled);
        var projection = FitTurretApplication.Compute(compiled, result, request.ModulePath, target, families);
        var status = projection.Status.ToString();
        status = char.ToLowerInvariant(status[0]) + status[1..];
        var scope = families == TurretApplicationFamilies.Projectile ? "selectedProjectileTurretBeforeResistances"
            : "selectedConventionalTurretBeforeResistances";
        return new(request.SchemaVersion, FitEvalContract.EngineVersion, session.Data.Build, session.Data.SourceSha256,
            scope, "initialCycleIgnoreReload",
            "directReferenceSurfaceSeparation", "explicitRelativeAngularSpeed", ReferenceRevision,
            ["statisticalMeanNotSampledOrGuaranteed", "successfulInitialActivationWithSelectedCharge",
                "notSustainableOrWholeShipDps", "noResistancesLockPaymentReloadExhaustionEwarOrHeatEvolution"],
            new("m", "rad/s", "s", "HP", "HP/s"), request.ModulePath, target, status,
            projection.UnavailableReason, projection.Source, projection.Attributes, projection.HitProbability,
            projection.MeanDamageMultiplier, projection.ExpectedShot, projection.ExpectedHpPerSecond, result.Issues);
    }
}
