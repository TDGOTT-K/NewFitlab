namespace NEngine.Rules.Eve.Combat;

/// <summary>
/// The frozen engine numbers events from 1 and uses that decimal text as cause and identity ("repair-17").
/// The kernel journal numbers from 0. Every place that orders or names by a frozen sequence converts here.
/// </summary>
public static class EveSequence
{
    public static long External(long journalSequence) => journalSequence + 1;

    /// <summary>Ordinal-string order of the frozen decimal identity, as an integer order key.</summary>
    public static long OrdinalKey(long journalSequence) => DecimalOrdinal.Key(External(journalSequence));
}

/// <summary>
/// Output event kinds. Names are exactly the frozen <c>CombatEventKind</c> names so projections and
/// explanations need no mapping table. Append only: a value, once published, never changes meaning.
/// </summary>
public enum EveEvent
{
    None = 0,
    Activated,
    ActivationFailed,
    AmmunitionConsumed,
    WeaponSampled,
    TurretResolved,
    ReloadStarted,
    ReloadCompleted,
    RepairScheduled,
    RepairApplied,
    RepairCancelled,
    DamageRequested,
    DamageAdjusted,
    LayeredDamageResolved,
    MissileLaunched,
    MissileAdvanced,
    MissileImpacted,
    MissileExpired,
    MissileApplicationResolved,
    DroneStateChanged,
    ShipDestroyed,
    LockLost,
    CommandAccepted,
    CommandRejected,
    EnergyResolved,
    EffectAttempted,
    EffectStarted,
    EffectEnded,
    StationResupplied,
    StationDocked,
    StationUndocked,
    WarpRequested, WarpPaid, WarpDeparted, WarpArrived, WarpFailed, WarpCancelled,
    HeatCycleCompleted, ThermalRoll, ThermalChance, ModuleHeatDamaged, ModuleBurnedOut,
}

/// <summary>Reason codes carried by events; text is the frozen literal (<see cref="EveReasonText"/>).</summary>
public enum EveReason
{
    None = 0,
    Hit,
    Miss,
    Wrecking,
    NoAmmo,
    InsufficientCapacitor,
    TargetUnavailable,
    TargetDestroyed,
    EntityNotInSpace,
    OutOfRange,
    TargetNotLocked,
    CoincidentGeometry,
    SourceDestroyed,
    ReloadRule,
    ModeDamageTaken,
    RepairAtStart,
    RepairAtEnd,
    SourceUnavailable,
    EntityDestroyed,
    TargetEmpty,
    NosAmountCondition,
    RecipientFull,
    ChanceFailed,
    Immune,
    Expired,
    EcmSourceException,
    SourceDeactivated,
    ReloadInProgress,
    CycleInProgress,
    MagazineFull,
    NoReserveAmmo,
    LockBusy,
    LockLimit,
    UnsupportedMechanism,
    DroneNotDeployed,
    DroneAlreadyDeployed,
    DroneReturning,
    DroneActiveLimit,
    DroneBandwidth,
    DroneOwnerLockRequired,
    DroneTargetControlRange,
    DroneControlRange,
    DroneDestroyed,
    DroneTaskChanged,
    WarpTooShort,
    ModuleBurnedOut,
<<<<<<< HEAD
    ModuleOffline,
=======
    CarrierDestroyed,
    CarrierLostInBay,
    DroneControlReset,
    DroneUncontrolled,
    DroneDamage,
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
}

/// <summary>Cold-path text for outputs and differential projections. Never compare these strings in rules.</summary>
public static class EveReasonText
{
    public static string? Of(EveReason reason) => reason switch
    {
        EveReason.None => null,
        EveReason.Hit => "HIT",
        EveReason.Miss => "MISS",
        EveReason.Wrecking => "WRECKING",
        EveReason.NoAmmo => "NO_AMMO",
        EveReason.InsufficientCapacitor => "INSUFFICIENT_CAPACITOR",
        EveReason.TargetUnavailable => "TARGET_UNAVAILABLE",
        EveReason.TargetDestroyed => "TARGET_DESTROYED",
        EveReason.EntityNotInSpace => "ENTITY_NOT_IN_SPACE",
        EveReason.OutOfRange => "OUT_OF_RANGE",
        EveReason.TargetNotLocked => "TARGET_NOT_LOCKED",
        EveReason.CoincidentGeometry => "COINCIDENT_GEOMETRY",
        EveReason.SourceDestroyed => "SOURCE_DESTROYED",
        EveReason.ReloadRule => "cycle-end-reserved-reload-v4",
        EveReason.ModeDamageTaken => "MODE_DAMAGE_TAKEN",
        EveReason.RepairAtStart => "start",
        EveReason.RepairAtEnd => "end",
        EveReason.SourceUnavailable => "SOURCE_UNAVAILABLE",
        EveReason.EntityDestroyed => "ENTITY_DESTROYED",
        EveReason.TargetEmpty => "TARGET_EMPTY",
        EveReason.NosAmountCondition => "NOS_AMOUNT_CONDITION",
        EveReason.RecipientFull => "RECIPIENT_FULL",
        EveReason.ChanceFailed => "CHANCE_FAILED",
        EveReason.Immune => "IMMUNE",
        EveReason.Expired => "EXPIRED",
        EveReason.EcmSourceException => "ECM_SOURCE_EXCEPTION",
        EveReason.SourceDeactivated => "SOURCE_DEACTIVATED",
        EveReason.ReloadInProgress => "RELOAD_IN_PROGRESS",
        EveReason.CycleInProgress => "CYCLE_IN_PROGRESS",
        EveReason.MagazineFull => "MAGAZINE_FULL",
        EveReason.NoReserveAmmo => "NO_RESERVE_AMMO",
        EveReason.LockBusy => "LOCK_BUSY",
        EveReason.LockLimit => "LOCK_LIMIT",
        EveReason.UnsupportedMechanism => "UNSUPPORTED_MECHANISM",
        EveReason.DroneNotDeployed => "DRONE_NOT_DEPLOYED",
        EveReason.DroneAlreadyDeployed => "DRONE_ALREADY_DEPLOYED",
        EveReason.DroneReturning => "DRONE_RETURNING",
        EveReason.DroneActiveLimit => "DRONE_ACTIVE_LIMIT",
        EveReason.DroneBandwidth => "DRONE_BANDWIDTH",
        EveReason.DroneOwnerLockRequired => "DRONE_OWNER_LOCK_REQUIRED",
        EveReason.DroneTargetControlRange => "DRONE_TARGET_CONTROL_RANGE",
        EveReason.DroneControlRange => "DRONE_CONTROL_RANGE",
        EveReason.DroneDestroyed => "DRONE_DESTROYED",
        EveReason.DroneTaskChanged => "DRONE_TASK_CHANGED",
        EveReason.WarpTooShort => "WARP_LOCAL_DISTANCE_TOO_SHORT",
        EveReason.ModuleBurnedOut => "MODULE_BURNED_OUT",
<<<<<<< HEAD
        EveReason.ModuleOffline => "MODULE_OFFLINE",
=======
        EveReason.CarrierDestroyed => "CARRIER_DESTROYED",
        EveReason.CarrierLostInBay => "CARRIER_LOST_IN_BAY",
        EveReason.DroneControlReset => "DRONE_CONTROL_RESET",
        EveReason.DroneUncontrolled => "DRONE_UNCONTROLLED",
        EveReason.DroneDamage => "DAMAGE",
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
        _ => throw new System.ArgumentOutOfRangeException(nameof(reason)),
    };
}
