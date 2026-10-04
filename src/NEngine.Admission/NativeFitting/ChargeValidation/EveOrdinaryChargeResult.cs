using System.Collections.Generic;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryChargeScope
{
    RawConventionalWeaponChargePair,
    RawConventionalWeaponChargePairAndWeaponSources,
}
public enum EveOrdinaryChargeStatus { LimitedComplete, Rejected, Unsupported }
public enum EveOrdinaryChargeFamily { ConventionalTurret, Missile }
public enum EveOrdinaryChargeFailureKind { Capability, Data, Unit, Value, Group, Size }
public enum EveOrdinaryChargeBarrier
{
    Defender, Disruption, Sensor, Tracking, Flex, Breacher, Bomb, CapacitorInjector,
    AncillaryRepair, FocusedInterdiction, CommandBurst, Probe, DeployedProbe, MiningCrystal,
    BreacherCharge, DefaultEffect,
}

public sealed record EveOrdinaryChargePair(int PairIndex, int ModuleIndex, int ModuleInstanceIndex,
    int ChargeInstanceIndex, EveFitInstance Module, EveFitInstance Charge,
    EveTypeDogmaMetadata? ModuleDogma, EveTypeDogmaMetadata? ChargeDogma)
{
    public EveStaticRecord ModuleTypeSource => Module.TypeSource!;
    public EveStaticRecord ChargeTypeSource => Charge.TypeSource!;
}

public sealed record EveOrdinaryChargeCompletedPair(EveOrdinaryChargePair Pair, EveOrdinaryChargeFamily Family);
public sealed record EveOrdinaryChargeAttempt(EveOrdinaryChargePair Pair, EveFitInstance Instance,
    int InstanceIndex, int AttributeId, int ExpectedUnit, EveAttributeValue Raw, EveAttributeMetadata? Definition);

public sealed record EveOrdinaryChargeDetails(string? FieldPath = null, int? TypeId = null,
    string? InstanceId = null, string? ResourceId = null, double? Used = null, double? Limit = null,
    int? SkillTypeId = null, IReadOnlyList<string>? Dependencies = null);
public sealed record EveOrdinaryChargeIssue(string Code, string Message);
public sealed record EveOrdinaryChargeFailure(EveOrdinaryChargeFailureKind Category, string Code, string Message,
    EveOrdinaryChargeDetails? Details, IReadOnlyList<EveOrdinaryChargeIssue>? Issues,
    EveOrdinaryChargePair Pair, EveOrdinaryChargeAttempt? Attempt, EveOrdinaryChargeBarrier? Barrier = null);

public sealed class EveOrdinaryChargeResult
{
    internal EveOrdinaryChargeResult(EveFitInstancePlan plan, List<EveOrdinaryChargeCompletedPair> completed,
        List<EveOrdinaryChargeAttempt> attempts, List<EveOrdinaryChargeAttempt> validated,
        EveOrdinaryChargeFailure? failure)
        : this(plan, completed, attempts, validated, failure,
            EveOrdinaryChargeScope.RawConventionalWeaponChargePair) { }

    internal EveOrdinaryChargeResult(EveFitInstancePlan plan, List<EveOrdinaryChargeCompletedPair> completed,
        List<EveOrdinaryChargeAttempt> attempts, List<EveOrdinaryChargeAttempt> validated,
        EveOrdinaryChargeFailure? failure, EveOrdinaryChargeScope scope)
    {
        Plan = plan; CompletedPairs = completed.AsReadOnly(); Attempts = attempts.AsReadOnly();
        ValidatedInputs = validated.AsReadOnly(); Failure = failure; Scope = scope;
    }
    public EveFitInstancePlan Plan { get; }
    public EveOrdinaryChargeScope Scope { get; }
    public EveOrdinaryChargeStatus Status => Failure is null ? EveOrdinaryChargeStatus.LimitedComplete
        : Failure.Category == EveOrdinaryChargeFailureKind.Capability ? EveOrdinaryChargeStatus.Unsupported
        : EveOrdinaryChargeStatus.Rejected;
    public IReadOnlyList<EveOrdinaryChargeCompletedPair> CompletedPairs { get; }
    public IReadOnlyList<EveOrdinaryChargeAttempt> Attempts { get; }
    public IReadOnlyList<EveOrdinaryChargeAttempt> ValidatedInputs { get; }
    public EveOrdinaryChargeFailure? Failure { get; }
}
