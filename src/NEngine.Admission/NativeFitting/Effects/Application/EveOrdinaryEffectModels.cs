using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryInstanceState { PilotSkipped, TypeDogmaMissing, EmptyEffects, HasEffects }
public enum EveOrdinaryEffectState
{
    ExternalSkillState, InstallationMarker, InactiveState, OutsideStaticProjection,
    ResolvedNoTargets, AppliedStatic,
}
public enum EveOrdinaryEffectFailure { DataBinding, Capability, Declaration }

public sealed record EveOrdinaryInstanceCoverage(int InstanceOrdinal, EveFitInstance Instance,
    EveFitDeclaredState? DeclaredState, EveOrdinaryInstanceState State, EveStaticRecord? TypeDogmaSource,
    EveStaticRecord? GroupSource, EveStaticRecord? CategorySource);
public sealed record EveOrdinaryEffectCoverage(int InstanceOrdinal, int EffectOrdinal,
    EveFitInstance Instance, EveFitDeclaredState? DeclaredState, EveTypeEffect Reference,
    EveStaticRecord TypeDogmaSource, EveStaticRecord GroupSource, EveStaticRecord CategorySource,
    EveEffectMetadata Effect, EveOrdinaryEffectState State, string? Reason, int? MatchedTargets);
public sealed record EveOrdinaryEffectError(EveOrdinaryEffectFailure Category, string Code, string Path,
    int? InstanceOrdinal, int? EffectOrdinal, EveFitInstance? Instance = null,
    EveFitDeclaredState? DeclaredState = null, EveTypeEffect? Reference = null,
    EveStaticRecord? TypeDogmaSource = null, EveStaticRecord? GroupSource = null,
    EveStaticRecord? CategorySource = null, EveEffectMetadata? Effect = null,
    EveDeclarativeEffectError? DeclarationError = null);
public sealed record EveOrdinaryEffectSelection(string SourceId, int EffectId,
    int InstanceOrdinal, int EffectOrdinal, EveDeclarativeEffectPlan Expansion);

public sealed class EveOrdinaryEffectApplicationResult
{
    internal EveOrdinaryEffectApplicationResult(EveOrdinaryEffectApplicationPlan? plan,
        EveOrdinaryEffectError? error, List<EveOrdinaryInstanceCoverage> instances,
        List<EveOrdinaryEffectCoverage> coverage, List<EveDeclarativeSemanticBinding> bindings)
    {
        Plan = plan; Error = error; InstanceCoverage = instances.AsReadOnly();
        Coverage = coverage.AsReadOnly(); SemanticBindings = bindings.AsReadOnly();
    }
    public EveOrdinaryEffectApplicationPlan? Plan { get; }
    public EveOrdinaryEffectError? Error { get; }
    public IReadOnlyList<EveOrdinaryInstanceCoverage> InstanceCoverage { get; }
    public IReadOnlyList<EveOrdinaryEffectCoverage> Coverage { get; }
    public IReadOnlyList<EveDeclarativeSemanticBinding> SemanticBindings { get; }
    public bool Succeeded => Plan is not null;
}

public sealed class EveOrdinaryEffectApplicationPlan
{
    internal EveOrdinaryEffectApplicationPlan(EveFitInstancePlan instances, AdmittedEveStaticData data,
        List<EveOrdinaryInstanceCoverage> instanceCoverage, List<EveOrdinaryEffectCoverage> coverage,
        List<EveOrdinaryEffectSelection> selections, List<EveDeclarativeSemanticBinding> bindings)
    {
        InstancePlan = instances; Data = data; InstanceCoverage = instanceCoverage.AsReadOnly();
        Coverage = coverage.AsReadOnly(); Selections = selections.AsReadOnly();
        SemanticBindings = bindings.AsReadOnly();
    }
    public string RuleVersion => "native-ordinary-effect-application-v1";
    public EveFitInstancePlan InstancePlan { get; }
    public AdmittedEveStaticData Data { get; }
    public string InputSha256 => InstancePlan.InputSha256;
    public EveStaticDataBinding Binding => Data.Binding;
    public string SubsetSha256 => Data.SubsetSha256;
    public string SourceManifestSha256 => Data.SourceManifestSha256;
    public IReadOnlyList<EveOrdinaryInstanceCoverage> InstanceCoverage { get; }
    public IReadOnlyList<EveOrdinaryEffectCoverage> Coverage { get; }
    public IReadOnlyList<EveOrdinaryEffectSelection> Selections { get; }
    public IReadOnlyList<EveDeclarativeSemanticBinding> SemanticBindings { get; }
}
