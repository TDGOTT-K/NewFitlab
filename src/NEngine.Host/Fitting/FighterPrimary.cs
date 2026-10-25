using System.Text.Json;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record FighterPrimaryRequest(string SchemaVersion, FitEvalRequest Fit, int FighterIndex);
public sealed record FighterPrimaryUnits(string Damage, string Cycle, string Rate, string Members);
public sealed record FighterPrimaryResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, int FighterIndex, string Status, string? Reason, string Scope,
    FighterPrimaryUnits Units, IReadOnlyList<int> SourceAttributeIds, FitFighterPrimaryProjection? Source,
    IReadOnlyList<FitIssue> Issues, IReadOnlyList<string> Exclusions);

/// <summary>Opt-in hypothetical primary capability; no launch, ability or full-fighter support claim.</summary>
public sealed class FighterPrimary(FittingSession session)
{
    public const string Version = "fighter-primary-v1";
    public const string Scope = "selectedFittedAttackMCapabilityBeforeAbilitySelection";

    public FighterPrimaryResponse Project(FighterPrimaryRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        if (request.FighterIndex < 0) throw RpcFault.InvalidParams("fighterIndex must be nonnegative.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var result = session.EvaluateFit(input, out var compiled);
        foreach (var issue in result.Issues)
            if (issue.Severity == IssueSeverity.Error)
                throw RpcFault.InvalidParams($"Fit admission failed: {issue.Code} at {issue.Path}.");
        var primary = FitFighterPrimary.Compute(compiled, result, request.FighterIndex);
        var reason = primary.Error is { } error ? JsonNamingPolicy.CamelCase.ConvertName(error.ToString()) : null;
        if (primary.Error is FighterPrimaryError.SourceNotFound or FighterPrimaryError.InvalidMemberCount
            or FighterPrimaryError.ActiveStateNotSupported)
            throw RpcFault.InvalidParams($"fighterPrimary: {reason}.");
        var status = primary.Error switch
        {
            null => "available",
            FighterPrimaryError.UnsupportedFighterFamily or FighterPrimaryError.UnsupportedPrimaryEffect
                or FighterPrimaryError.UnsupportedEffectMetadata
                or FighterPrimaryError.UnsupportedUnits => "unsupported",
            _ => "unavailable",
        };
        return new(Version, FitEvalContract.EngineVersion, session.Data.Build, session.Data.SourceSha256,
            request.FighterIndex, status, reason, Scope, new("HP", "s", "HP/s", "count"),
            [2215, 2226, 2227, 2228, 2229, 2230, 2233], primary.Source, result.Issues,
            ["launchAndTubeAdmission", "bayStackProjection", "abilityActivation", "otherAbilities",
                "reloadAndSustainability", "targetApplication", "runtimeDelivery", "fullFighterDamage"]);
    }
}
