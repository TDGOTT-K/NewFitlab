namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryQualificationScope
{
    SlotCapacityRigSizeCpuPowergridCalibration = 0,
    SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibration = 1,
    SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponDamageAndParameters = 2,
}
public enum EveOrdinaryQualificationFailureKind
{
    SessionBinding, SessionState, ReadFault, Unsupported, Unit, ResourceValue,
    WeaponValue, WeaponParameters, ConsumerArithmetic,
}

public sealed record EveOrdinaryQualificationFailure(EveOrdinaryQualificationFailureKind Kind,
    string Code, string Message, int? ReadIndex = null, EveNativeQualificationRead? Attempt = null,
    EveNativeQualificationCapability? Capability = null)
{
    public object? Details => null;
    public object? Issues => null;
    public EveOrdinaryWeaponFailureContext? WeaponContext { get; init; }
}

public sealed record EveOrdinaryQualificationDetails(string? FieldPath, int? TypeId, string? InstanceId,
    string? ResourceId, double? Used, double? Limit, int? SkillTypeId, IReadOnlyList<string>? Dependencies);

public sealed record EveOrdinaryQualificationDiagnostic(string Code, string Message, string? InstanceId,
    EveOrdinaryQualificationDetails? Details, EveInstallationSlotDescription? Origin,
    IReadOnlyList<EveNativeQualificationRead> Sources);

public sealed record EveOrdinaryQualificationResource(string Id, string Unit, double Used, double Capacity,
    IReadOnlyList<EveNativeQualificationRead> Sources)
{
    public double Remaining => Capacity - Used;
    public bool WithinCapacity => Used <= Capacity;
}

/// <summary>Limited Analyze policy; completeness never claims full installation or execution qualification.</summary>
public sealed class EveOrdinaryQualificationResult
{
    internal EveOrdinaryQualificationResult(EveOrdinaryQualificationPlan plan,
        EveOrdinaryQualificationFailure? failure, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources,
        IReadOnlyList<EveNativeQualificationRead> reads)
        : this(plan, failure, diagnostics, warnings, resources, reads, []) { }

    internal EveOrdinaryQualificationResult(EveOrdinaryQualificationPlan plan,
        EveOrdinaryQualificationFailure? failure, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources,
        IReadOnlyList<EveNativeQualificationRead> reads, List<EveOrdinaryCompletedWeaponCheck> weapons)
    {
        Plan = plan; Failure = failure; Diagnostics = diagnostics.AsReadOnly();
        Warnings = warnings.AsReadOnly(); Resources = resources.AsReadOnly();
        // Own the exact observed prefix: callers may subsequently close or advance the supplied session.
        Reads = Array.AsReadOnly(reads.ToArray());
        CompletedWeaponChecks = weapons.AsReadOnly();
    }
    public EveOrdinaryQualificationPlan Plan { get; }
    public EveOrdinaryQualificationScope Scope
        => Plan.WeaponPlan is not null
            ? EveOrdinaryQualificationScope
                .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponDamageAndParameters
            : Plan.GroupPlan is null ? EveOrdinaryQualificationScope.SlotCapacityRigSizeCpuPowergridCalibration
            : EveOrdinaryQualificationScope.SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibration;
    public bool IsComplete => Failure is null;
    public bool PermitsUserReads => IsComplete && Diagnostics.Count == 0;
    public EveOrdinaryQualificationFailure? Failure { get; }
    public IReadOnlyList<EveOrdinaryQualificationDiagnostic> Diagnostics { get; }
    public IReadOnlyList<EveOrdinaryQualificationDiagnostic> Warnings { get; }
    public IReadOnlyList<EveOrdinaryQualificationResource> Resources { get; }
    public IReadOnlyList<EveNativeQualificationRead> Reads { get; }
    public IReadOnlyList<EveOrdinaryCompletedWeaponCheck> CompletedWeaponChecks { get; }
}
