using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryEffectState
{
    ExternalSkillState, InstallationMarker, InactiveState, OutsideStaticProjection,
    AppliedStatic, ResolvedNoTargets, Unsupported,
}
public enum EveOrdinaryEffectFailure { DataBinding, Capability, Declaration, State, Installation, Skill, Hull }

public sealed record EveOrdinaryEffectError(EveOrdinaryEffectFailure Category, string Code,
    string Path, int? CoverageIndex = null, EveDeclarativeEffectError? Declaration = null);

public sealed record EveOrdinaryEffectCoverage(int InstanceOrdinal, int EffectOrdinal, string SourceId,
    int TypeId, int GroupId, int CategoryId, int EffectId, string Name, int EffectCategoryId, bool IsDefault,
    bool Online, bool Overheated, EveFitDeclaredState? DeclaredState, EveStaticRecord TypeDogmaSource,
    EveStaticRecord EffectSource, EveOrdinaryEffectState State, int? TargetCount,
    EveOrdinaryEffectError? Error);

public sealed class EveOrdinaryEffectResult
{
    internal EveOrdinaryEffectResult(EveOrdinaryEffectPlan? plan, EveOrdinaryEffectError? error,
        List<EveOrdinaryEffectCoverage> coverage, List<EveDeclarativeSemanticBinding> bindings)
        : this(plan, error, coverage, bindings, null) { }

    internal EveOrdinaryEffectResult(EveOrdinaryEffectPlan? plan, EveOrdinaryEffectError? error,
        List<EveOrdinaryEffectCoverage> coverage, List<EveDeclarativeSemanticBinding> bindings,
        IReadOnlyList<EveOrdinaryStateDiagnostic>? stateDiagnostics)
        : this(plan, error, coverage, bindings, stateDiagnostics, null) { }

    internal EveOrdinaryEffectResult(EveOrdinaryEffectPlan? plan, EveOrdinaryEffectError? error,
        List<EveOrdinaryEffectCoverage> coverage, List<EveDeclarativeSemanticBinding> bindings,
        IReadOnlyList<EveOrdinaryStateDiagnostic>? stateDiagnostics,
        EveInstallationValidationResult? installationValidation)
        : this(plan, error, coverage, bindings, stateDiagnostics, installationValidation,
            Array.Empty<EveOrdinarySkillDiagnostic>()) { }

    internal EveOrdinaryEffectResult(EveOrdinaryEffectPlan? plan, EveOrdinaryEffectError? error,
        List<EveOrdinaryEffectCoverage> coverage, List<EveDeclarativeSemanticBinding> bindings,
        IReadOnlyList<EveOrdinaryStateDiagnostic>? stateDiagnostics,
        EveInstallationValidationResult? installationValidation,
        IReadOnlyList<EveOrdinarySkillDiagnostic> skillDiagnostics)
        : this(plan, error, coverage, bindings, stateDiagnostics, installationValidation, skillDiagnostics, null) { }

    internal EveOrdinaryEffectResult(EveOrdinaryEffectPlan? plan, EveOrdinaryEffectError? error,
        List<EveOrdinaryEffectCoverage> coverage, List<EveDeclarativeSemanticBinding> bindings,
        IReadOnlyList<EveOrdinaryStateDiagnostic>? stateDiagnostics,
        EveInstallationValidationResult? installationValidation,
        IReadOnlyList<EveOrdinarySkillDiagnostic> skillDiagnostics, EveOrdinaryHullResult? hullValidation)
    {
        Plan = plan; Error = error; Coverage = coverage.AsReadOnly(); SemanticBindings = bindings.AsReadOnly();
        StateDiagnostics = stateDiagnostics ?? Array.Empty<EveOrdinaryStateDiagnostic>();
        InstallationValidation = installationValidation;
        SkillDiagnostics = skillDiagnostics;
        HullValidation = hullValidation;
    }
    public EveOrdinaryEffectPlan? Plan { get; }
    public EveOrdinaryEffectError? Error { get; }
    public bool Succeeded => Plan is not null;
    public IReadOnlyList<EveOrdinaryEffectCoverage> Coverage { get; }
    public IReadOnlyList<EveDeclarativeSemanticBinding> SemanticBindings { get; }
    public IReadOnlyList<EveOrdinaryStateDiagnostic> StateDiagnostics { get; }
    public EveInstallationValidationResult? InstallationValidation { get; }
    public IReadOnlyList<EveOrdinarySkillDiagnostic> SkillDiagnostics { get; }
    public EveOrdinaryHullResult? HullValidation { get; }
}

public sealed class EveOrdinaryEffectPlan
{
    internal EveOrdinaryEffectPlan(EveFitInstancePlan instances, List<EveDeclarativeEffectPlan> expansions,
        List<EveOrdinaryEffectCoverage> coverage, List<EveDeclarativeSemanticBinding> bindings)
    {
        InstancePlan = instances; Expansions = expansions.AsReadOnly();
        Coverage = coverage.AsReadOnly(); SemanticBindings = bindings.AsReadOnly();
    }
    public EveFitInstancePlan InstancePlan { get; }
    public string InputSha256 => InstancePlan.InputSha256;
    public EveStaticDataBinding Binding => InstancePlan.Binding;
    public string SubsetSha256 => InstancePlan.SubsetSha256;
    public string SourceManifestSha256 => InstancePlan.SourceManifestSha256;
    public IReadOnlyList<EveDeclarativeEffectPlan> Expansions { get; }
    public IReadOnlyList<EveOrdinaryEffectCoverage> Coverage { get; }
    public IReadOnlyList<EveDeclarativeSemanticBinding> SemanticBindings { get; }
}
