using System.Text.Json.Serialization;

namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryQualificationScope
{
    SlotCapacityRigSizeCpuPowergridCalibration = 0,
    SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibration = 1,
    SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponDamageAndParameters = 2,
    SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponDamageParametersAndFlights = 3,
    SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTails = 4,
    SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTailsAndEmptyDroneResources = 5,
    SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTailsAndEmptyDroneBay = 6,
}
public enum EveOrdinaryQualificationFailureKind
{
    SessionBinding, SessionState, ReadFault, Unsupported, Unit, ResourceValue,
    WeaponValue, WeaponParameters, ConsumerArithmetic,
    MissileFlight,
    WeaponReload,
    DroneCount,
    DroneControlRange,
}

public sealed record EveOrdinaryQualificationFailure(EveOrdinaryQualificationFailureKind Kind,
    string Code, string Message, int? ReadIndex = null, EveNativeQualificationRead? Attempt = null,
    EveNativeQualificationCapability? Capability = null)
{
    public object? Details => null;
    public object? Issues => null;
    public EveOrdinaryWeaponFailureContext? WeaponContext { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EveOrdinaryWeaponReloadResult? ReloadContext { get; init; }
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
        : this(plan, failure, diagnostics, warnings, resources, reads, weapons, []) { }

    internal EveOrdinaryQualificationResult(EveOrdinaryQualificationPlan plan,
        EveOrdinaryQualificationFailure? failure, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources,
        IReadOnlyList<EveNativeQualificationRead> reads, List<EveOrdinaryCompletedWeaponCheck> weapons,
        List<EveOrdinaryCompletedMissileFlight> flights)
        : this(plan, failure, diagnostics, warnings, resources, reads, weapons, flights, []) { }

    internal EveOrdinaryQualificationResult(EveOrdinaryQualificationPlan plan,
        EveOrdinaryQualificationFailure? failure, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources,
        IReadOnlyList<EveNativeQualificationRead> reads, List<EveOrdinaryCompletedWeaponCheck> weapons,
        List<EveOrdinaryCompletedMissileFlight> flights, List<EveOrdinaryCompletedWeaponTail> tails)
        : this(plan, failure, diagnostics, warnings, resources, reads, weapons, flights, tails, null) { }

    internal EveOrdinaryQualificationResult(EveOrdinaryQualificationPlan plan,
        EveOrdinaryQualificationFailure? failure, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources,
        IReadOnlyList<EveNativeQualificationRead> reads, List<EveOrdinaryCompletedWeaponCheck> weapons,
        List<EveOrdinaryCompletedMissileFlight> flights, List<EveOrdinaryCompletedWeaponTail> tails,
        EveOrdinaryEmptyDroneBay? droneBay)
    {
        Plan = plan; Failure = failure; Diagnostics = diagnostics.AsReadOnly();
        Warnings = warnings.AsReadOnly(); Resources = resources.AsReadOnly();
        // Own the exact observed prefix: callers may subsequently close or advance the supplied session.
        Reads = Array.AsReadOnly(reads.ToArray());
        CompletedWeaponChecks = weapons.AsReadOnly();
        CompletedMissileFlights = flights.AsReadOnly();
        CompletedWeaponTails = tails.AsReadOnly();
        DroneBay = droneBay;
    }
    public EveOrdinaryQualificationPlan Plan { get; }
    public EveOrdinaryQualificationScope Scope
        => Plan.EmptyDroneBay
            ? EveOrdinaryQualificationScope
                .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTailsAndEmptyDroneBay
            : Plan.EmptyDroneResources
            ? EveOrdinaryQualificationScope
                .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTailsAndEmptyDroneResources
            : Plan.TailPlan is not null
            ? EveOrdinaryQualificationScope
                .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTails
            : Plan.FlightPlan is not null
            ? EveOrdinaryQualificationScope
                .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponDamageParametersAndFlights
            : Plan.WeaponPlan is not null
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
    public IReadOnlyList<EveOrdinaryCompletedMissileFlight> CompletedMissileFlights { get; }
    public IReadOnlyList<EveOrdinaryCompletedWeaponTail> CompletedWeaponTails { get; }
    public EveOrdinaryEmptyDroneBay? DroneBay { get; }
}
