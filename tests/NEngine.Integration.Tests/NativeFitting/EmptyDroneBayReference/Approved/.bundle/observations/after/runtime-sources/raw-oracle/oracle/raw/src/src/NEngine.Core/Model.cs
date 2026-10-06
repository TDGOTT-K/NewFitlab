namespace NEngine.Core;

public record Vec3(double X, double Y, double Z)
{
    public static Vec3 Zero { get; } = new(0, 0, 0);
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 a, double b) => new(a.X * b, a.Y * b, a.Z * b);
    public double Length() => Math.Sqrt(X * X + Y * Y + Z * Z);
}
public record AbilityDefinition
{
    public Dogma.DefenderParameters? Defender { get; init; }
    public string? AutoTargetingPolicy { get; init; }
    public Dogma.BreacherPodParameters? Breacher { get; init; }
    public EcmDefinition? BurstJammer { get; init; }
    public CycleModeSettings? CycleMode { get; init; }
    public BastionCycleSettings? Bastion { get; init; }
    public ShipMicroJumpSettings? ShipJump { get; init; }
    public InstalledCrystal? Crystal { get; init; }
    public FighterJumpDefinition? FighterJump { get; init; }
    public string? EffectFalloffRef { get; init; }
    public FighterAttackDefinition? FighterAttack { get; init; }
    public FighterAbilitySettings? FighterAbility { get; init; }
    public ReloadDefinition? Reload { get; init; }
    public VortonDefinition? Vorton { get; init; }
    public BombDefinition? Bomb { get; init; }
    public MissileApplicationDefinition? MissileApplication { get; init; }
    public TurretDefinition? Turret { get; init; }
    public EnergyDefinition? Energy { get; init; }
    public RepairDefinition? Repair { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeAncillaryRepairBinding? AncillaryRepair { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeMutadaptiveRepairBinding? MutadaptiveRepair { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeReactiveArmorBinding? ReactiveArmor { get; init; }
    public required string Id { get; init; }
    public required string Mechanism { get; init; }
    public Dictionary<string, string> Stats { get; init; } = [];
    public int Ammo { get; init; } = 100;
    public int AmmoPerActivation { get; init; } = 1;
    public List<EffectDefinition> Effects { get; init; } = [];
    public SpoolDefinition? Spool { get; init; }
    public Dogma.DamageProfile? DamageProfile { get; init; }
}
public record ShipDefinition
{
    public BattleFuelBinding? BattleFuel {get;init;}
    public Dictionary<int,long> ModeFuel { get; init; } = [];
    public ShipFacing? Facing { get; init; }
    public NativeObservatoryPlan? Observatory { get; init; }
    public JumpArrival? JumpArrival { get; init; }
    public NativeFighterBinding? NativeFighter { get; init; }
    public NativeDroneBinding? NativeDrone { get; init; }
    public TransportDoomsdayBinding? TransportDoomsday {get;init;}
    public BeamDoomsdayBinding? BeamDoomsday {get;init;}
    public DoomsdayBinding? Doomsday {get;init;}
    public NaniteRepairBinding? NaniteRepair {get;init;}
    public TargetCountLimits? TargetCountLimits { get; init; }
    public EcmReceiver? EcmReceiver { get; init; }
    public SensorStrengths? SensorStrengths { get; init; }
    public SensorBoostReceiver? SensorBoostReceiver { get; init; }
    public SensorDampeningReceiver? SensorDampeningReceiver { get; init; }
    public TargetingDefinition? Targeting { get; init; }
    public Dictionary<string,int> AmmoCargo { get; init; } = [];
    public double EnergyWarfareMultiplier { get; init; }=1;
    public NativeMotionBinding? FittingGraph { get; init; }
    public FighterBaySettings? FighterBay { get; init; }
    public FighterSettings? Fighter { get; init; }
    public RemoteAssistanceSettings RemoteAssistance { get; init; } = new();
    public PhysicalMotionDefinition? PhysicalMotion { get; init; }
    public DroneBaySettings? DroneBay { get; init; }
    public DroneSettings? Drone { get; init; }
    public string? InertiaTimeRef { get; init; }
    public string? SignatureRadiusRef { get; init; }
    public required string Id { get; init; }
    public required string Team { get; init; }
    public Vec3 Position { get; init; } = Vec3.Zero;
    public Vec3 Velocity { get; init; } = Vec3.Zero;
    public string? HitpointsRef { get; init; }
    public LayeredDefense? Defense { get; init; }
    public required string CapacitorRef { get; init; }
    public RechargeDefinition? CapacitorRecharge { get; init; }
    public RechargeDefinition? ShieldRecharge { get; init; }
    public required string MaxSpeedRef { get; init; }
    public string? LockRangeRef { get; init; }
    public string? LockDurationRef { get; init; }
    public List<EffectChannel> EffectImmunities { get; init; } = [];
    public Dictionary<EffectChannel, string> EffectResistanceRefs { get; init; } = [];
    public List<AbilityDefinition> Abilities { get; init; } = [];
    public List<ModeDefinition> Modes { get; init; } = [];
    public string? InitialModeId { get; init; }
    public string? ModeSwitchCooldownRef { get; init; }
}
public record Scenario
{
    public Dictionary<string,StasisProbeBinding> StasisProbeLaunchers {get;init;}=[];
    public Dictionary<string,WarpProbeBinding> WarpProbeLaunchers {get;init;}=[];
    public Dictionary<string,ProbeBinding> ProbeLaunchers {get;init;}=[];
    public string? DirectionalScanPolicy {get;init;}
    public string? MiningSurveyPolicy {get;init;}
    public CollectionEnvironment? CollectionEnvironment {get;init;}
    public HackingEnvironment? HackingEnvironment {get;init;}
    public Dictionary<string,List<HackingModuleDefinition>> HackingModules {get;init;}=[];
    public Dictionary<string,List<SalvageModuleDefinition>> SalvageModules {get;init;}=[];
    public Dictionary<string,List<MiningModuleDefinition>> MiningModules {get;init;}=[];
    public Dictionary<string,CollectionHold> CollectionHolds {get;init;}=[];
    public RemoteRepairEnvironment? RemoteRepairEnvironment { get; init; }
    public List<InterdictionFieldPlan> InterdictionFields { get; init; } = [];
    public WarpEntryPolicy? WarpEntry { get; init; }
    public string? CarriedEntityWarpPolicy { get; init; }
    public List<SpatialTrip> SpatialTrips { get; init; } = [];
    public SensorPolicy Sensors { get; init; } = new();
    public long? TimeLimitUs { get; init; }
    public int SchemaVersion { get; init; } = 1;
    public required string Id { get; init; }
    public string Profile { get; init; } = "synthetic-v1";
    public ulong Seed { get; init; } = 1;
    public required AttributeDocument Attributes { get; init; }
    public List<ShipDefinition> Ships { get; init; } = [];
}
public sealed record AbilityState
{
    public Dogma.DefenderParameters? Defender { get; init; }
    public long DefenderLaunches { get; set; }
    public string? AutoTargetingPolicy { get; init; }
    public Dogma.BreacherPodParameters? Breacher { get; init; }
    public EcmSettings? BurstJammer { get; init; }
    public CycleModeSettings? CycleMode { get; init; }
    public BastionCycleSettings? Bastion { get; init; }
    public ShipMicroJumpSettings? ShipJump { get; init; }
    public InstalledCrystal? Crystal { get; init; }
    public CrystalWearState? CrystalWear { get; set; }
    public CrystalStatus? CrystalStatus=>CrystalRuntime.Observe(this);
    public long ReactivationReadyAtUs { get; set; }
    public double? MissileSignatureRadiusMeters { get; init; }
    public FighterJumpSettings? FighterJump { get; init; }
    public Vec3? FighterJumpDirection { get; set; }
    public ActivationRetry? Retry { get; set; }
    public string? ChargeChangeId { get; set; }
    public Dictionary<string,long> AmmoConsumedByPool { get; init; } = [];
    public FighterAttackSettings? FighterAttack { get; init; }
    public FighterAbilitySettings? FighterAbility { get; init; }
    public ReloadSettings? ReloadSettings { get; init; }
    public ReloadState Reload { get; init; } = new();
    public VortonSettings? Vorton { get; init; }
    public BombSettings? Bomb { get; init; }
    public Vec3? BombDirection { get; set; }
    public Vec3? BeamAim {get;set;}
    public Vec3? BeamEndAim {get;set;}
    public Vec3? BombAimPoint { get; set; }
    public MissileApplicationSettings? MissileApplication { get; init; }
    public TurretSettings? Turret { get; init; }
    public EnergyPayload? Energy { get; init; }
    public RepairPayload? Repair { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeAncillaryRepairBinding? AncillaryRepair { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeMutadaptiveRepairBinding? MutadaptiveRepair { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MutadaptiveRepairProgress? MutadaptiveProgress { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeReactiveArmorBinding? ReactiveArmor { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReactiveArmorProgress? ReactiveArmorProgress { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long AncillaryFueledActivations { get; set; }
    public Dogma.DamageProfile? DamageProfile { get; init; }
    public required string Id { get; init; }
    public required string Mechanism { get; init; }
    public double Damage { get; init; }
    public long CycleUs { get; init; }
    public double CapacitorCost { get; init; }
    public double Range { get; init; }
    public double MissileSpeed { get; init; }
    public double MissileHp { get; init; }
    public long FlightLifetimeUs { get; init; }
    public int Ammo { get; set; }
    public int AmmoPerActivation { get; init; } = 1;
    public long ReadyAtUs { get; set; }
    public bool Active { get; set; }
    public string? TargetId { get; set; }
    public long Activations { get; set; }
    public List<EffectPayload> Effects { get; init; } = [];
    public SpoolSettings? SpoolSettings { get; init; }
    public SpoolState Spool { get; init; } = new();
}
public sealed record ShipState
{
    public ShipFacing? Facing { get; set; }
    public ObservatoryRuntime? Observatory { get; set; }
    public JumpCloakingState? JumpCloak { get; set; }
    public Dictionary<string,CloakRuntime> Cloaks { get; init; } = [];
    public CrystalBattleLedgerState? CrystalLedger { get; set; }
    public string SpatialPresence { get; set; }="local";
    public Dictionary<string,ModuleThermalState> ModuleThermal { get; init; } = [];
    public Dictionary<string,WeaponOverloadState> WeaponOverload { get; init; } = [];
    public Dictionary<string,HeatAnchor> RackHeat { get; init; } = [];
    public Dictionary<string,string> ScriptSelections { get; init; } = [];
    public TargetCountLimits? TargetCountLimits { get; init; }
    public TargetSlotUsage? TargetSlots=>TargetCounts.View(this);
    public EcmReceiver? EcmReceiver { get; init; }
    public SensorStrengths? SensorStrengths { get; init; }
    public SensorBoostReceiver? SensorBoostReceiver { get; init; }
    public SensorDampeningReceiver? SensorDampeningReceiver { get; init; }
    public TargetingSettings? Targeting { get; init; }
    public Dictionary<string,TargetLockTiming> LockTimings { get; init; } = [];
    public Dictionary<string,int> AmmoCargo { get; init; } = [];
    public double EnergyWarfareMultiplier { get; init; }=1;
    public FighterBaySettings? FighterBay { get; init; }
    public FighterState? Fighter { get; set; }
    public RemoteAssistanceSettings RemoteAssistance { get; init; } = new();
    public PhysicalMotionParameters? PhysicalMotion { get; init; }
    public DroneBaySettings? DroneBay { get; init; }
    public DroneState? Drone { get; set; }
    public string EntityKind=>Observatory is not null?"observatory":Fighter is not null?"fighterSquadron":Drone is null?"ship":"drone";
    public DroneTaskState? DroneTask { get; set; }
    public PointGuidance? PointGuidance { get; set; }
    public NavigationState? Navigation { get; set; }
    public double? InertiaSeconds { get; init; }
    public MotionAnchor? Motion { get; set; }
    public double? SignatureRadiusMeters { get; init; }
    public RechargeState? CapacitorRecharge { get; set; }
    public RechargeState? ShieldRecharge { get; set; }
    public LayeredDefense? Defense { get; set; }
    public required string Id { get; init; }
    public required string Team { get; init; }
    public required Vec3 Position { get; set; }
    public required Vec3 Velocity { get; set; }
    public double Hitpoints { get; set; }
    public double Capacitor { get; set; }
    public double MaxSpeed { get; init; }
    // Defaults below are the documented synthetic-v1 baseline, not missing EVE data fallbacks.
    public double BaseLockRange { get; init; } = 100000;
    public double BaseLockDurationSeconds { get; init; } = 1;
    public Vec3? CommandedVelocity { get; set; }
    public CapabilitySnapshot? Capabilities { get; set; }
    public List<EffectChannel> EffectImmunities { get; init; } = [];
    public Dictionary<EffectChannel, double> EffectResistances { get; init; } = [];
    public List<AbilityState> Abilities { get; init; } = [];
    public List<ModeState> Modes { get; init; } = [];
    public string? CurrentModeId { get; set; }
    public string? InitialModeId { get; init; }
    public long ModeSwitchCooldownUs { get; init; }
    public long ModeReadyAtUs { get; set; }
    public long ModeChangedAtUs { get; set; }
    public long ModeSwitches { get; set; }
    public bool Destroyed { get; set; }
    public Dictionary<string, long> Locks { get; init; } = [];
    public Dictionary<string, double> LockProgress { get; init; } = [];
    public List<string> CompletedLocks { get; init; } = [];
}
public sealed record MissileState
{
    public string TargetKind { get; init; } = "ship";
    public Dogma.DefenderParameters? Defender { get; init; }
    public Dogma.BreacherPodParameters? Breacher { get; init; }
    public double? SignatureRadiusMeters { get; init; }
    public string? LaunchChargeKey { get; init; }
    public long LaunchCycleUs { get; init; }
    public long LaunchSpoolCycles { get; init; }
    public Vec3? LaunchPosition { get; init; }
    public IReadOnlyDictionary<string,RangedEffectApplication> LaunchRangeSamples { get; init; } = new Dictionary<string,RangedEffectApplication>();
    public string? EmitterId { get; init; }
    public long LaunchedAtUs { get; init; }
    public IReadOnlyList<string> LaunchEffectIds { get; init; } = [];
    public MissileApplicationSettings? Application { get; init; }
    public required string AbilityId { get; init; }
    public Dogma.DamageProfile? DamageProfile { get; init; }
    public required string Id { get; init; }
    public required string SourceId { get; init; }
    public required string TargetId { get; init; }
    public required string ActivationId { get; init; }
    public required Vec3 Position { get; set; }
    public double Speed { get; init; }
    public double Damage { get; init; }
    public double Hitpoints { get; set; }
    public long ExpiresAtUs { get; init; }
    public string Status { get; set; } = "inFlight";
    public bool ReadyToImpact { get; set; }
}
public sealed record WorldState
{
    public List<NativeBurstProjectorShot> BurstProjectorShots {get;init;}=[];
    public List<NativeDefenderActivation> DefenderActivations { get; init; } = [];
    public List<BreacherAttachment> BreacherAttachments { get; init; } = [];
    public Dictionary<string,BreacherTargetClock> BreacherClocks { get; init; } = [];
    public List<BreacherTick> BreacherTicks { get; init; } = [];
    public Dictionary<string,StasisProbeBinding> StasisProbeLaunchers {get;init;}=[];
    public Dictionary<string,WarpProbeBinding> WarpProbeLaunchers {get;init;}=[];
    public Dictionary<string,ProbeBinding> ProbeLaunchers {get;init;}=[];
    public List<StasisProbeState> StasisProbes {get;init;}=[];
    public List<WarpProbeState> WarpProbes {get;init;}=[];
    public List<ProbeSpace> ProbeEntities {get;init;}=[];
    public string? DirectionalScanPolicy {get;init;}
    public string? MiningSurveyPolicy {get;init;}
    public CollectionEnvironment? CollectionEnvironment {get;init;}
    public HackingEnvironment? HackingEnvironment {get;init;}
    public Dictionary<string,List<HackingModuleDefinition>> HackingModules {get;init;}=[];
    public Dictionary<string,List<SalvageModuleDefinition>> SalvageModules {get;init;}=[];
    public Dictionary<string,List<MiningModuleDefinition>> MiningModules {get;init;}=[];
    public Dictionary<string,CollectionHold> CollectionHolds {get;init;}=[];
    public List<HackingSession> HackingSessions {get;init;}=[];
    public List<HackingSiteState> HackingSites {get;init;}=[];
    public List<DirectionalScanRun> DirectionalScans {get;init;}=[];
    public List<MiningSurveyRun> MiningSurveys {get;init;}=[];
    public List<CollectionSiteState> CollectionSites {get;init;}=[];
    public List<CollectionCycle> CollectionCycles {get;init;}=[];
    public WorldReplayJournal? ReplayJournal {get;set;}
    public Dictionary<string,Dictionary<string,Dictionary<int,long>>> CollectionResourceCargo {get;init;}=[];
    public Dictionary<string,Dictionary<int,long>> CollectedCargo {get;init;}=[];
    public List<CollectionCargoTransfer> CollectionTransfers {get;init;}=[];
    public Dictionary<string,Dictionary<int,long>> CollectionPayloads {get;init;}=[];
    // Ephemeral native graph query position, never part of wire/checkpoint state.
    internal long? NativeGraphBeforeSequence { get; init; }
    internal AncillaryPaidContext? AncillaryPaidContext { get; init; }
    internal MutadaptivePaidContext? MutadaptivePaidContext { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    internal long? ReactiveArmorBeforeSequence { get; init; }
    public Dictionary<string,ReloadLifecycle> ReloadLifecycles { get; init; } = [];
    public Dictionary<string,string> ActiveReloadLifecycles { get; init; } = [];
    public Dictionary<string,CrystalLifecycle> CrystalLifecycles {get;init;}=[];
    public Dictionary<string,ScriptLifecycleLane> ScriptLifecycles { get; init; } = [];
    public Dictionary<string,LockLifecycle> LockLifecycles { get; init; } = [];
    public Dictionary<string,string> ActiveLockLifecycles { get; init; } = [];
    public List<OrdinaryShipDestruction> ShipDestructions { get; init; } = [];
    public List<ShipMicroJumpPlan> ShipJumps { get; init; } = [];
    public List<ModeCycleState> CycleModes { get; init; } = [];
    public List<BastionCycleState> BastionCycles { get; init; } = [];
    public Dictionary<string,BattleFuelAccount> BattleFuelAccounts {get;init;}=[];
    public Dictionary<string,ModeResourceAccount> ModeResourceAccounts { get; init; } = [];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ModeEventJournal? ModeEventJournal { get; set; }
    public Dictionary<string,ScriptExecutionLane> ScriptExecutions { get; init; } = [];
    public Dictionary<long,ScriptExecutionOrigin> ScriptExecutionOrigins { get; init; } = [];
    public Dictionary<string,ScriptFeedbackLane> ScriptFeedback { get; init; } = [];
    public Dictionary<string,ScriptCommandOutcome> ScriptCommandOutcomes { get; init; } = [];
    public Dictionary<string,ScriptActivationOrigin> ScriptActivationOrigins { get; init; } = [];
    public RemoteRepairEnvironment? RemoteRepairEnvironment { get; init; }
    public List<NativeCloakTransition> CloakHistory { get; init; } = [];
    public List<JumpCloakRecord> JumpCloakHistory { get; init; } = [];
    public List<ObservatoryPulseRecord> ObservatoryPulses { get; init; } = [];
    public List<ObservatoryDeploymentRecord> ObservatoryDeployments { get; init; } = [];
    public List<InterdictionEmitterState> InterdictionEmitters { get; init; } = [];
    public List<InterdictionFieldState> InterdictionFields { get; init; } = [];
    public WarpEntryPolicy? WarpEntry { get; init; }
    public string? CarriedEntityWarpPolicy { get; init; }
    public long? WarpEntryCheckedAtUs { get; set; }
    public List<WarpRequestState> WarpRequests { get; init; } = [];
    public List<SpatialTripState> SpatialTrips { get; init; } = [];
    public SensorPolicy Sensors { get; init; } = new();
    public List<ThermalDamageRoll> ThermalDamageRolls { get; init; } = [];
    public Dictionary<string,NaniteRepairBinding> NaniteBindings {get;init;}=[];
    public List<NaniteRepairJob> NaniteRepairs {get;init;}=[];
    public Dictionary<string,BeamDoomsdayBinding> BeamDoomsdayBindings {get;init;}=[];
    public Dictionary<string,Dictionary<int,long>> BeamDoomsdayFuel {get;init;}=[];
    public List<BeamDoomsdayShot> BeamDoomsdayShots {get;init;}=[];
    public Dictionary<string,TransportDoomsdayBinding> TransportDoomsdayBindings {get;init;}=[];
    public Dictionary<string,Dictionary<int,long>> TransportDoomsdayFuel {get;init;}=[];
    public List<TransportDoomsdayShot> TransportDoomsdayShots {get;init;}=[];
    public Dictionary<string,DoomsdayBinding> DoomsdayBindings {get;init;}=[];
    public Dictionary<string,Dictionary<int,long>> DoomsdayFuel {get;init;}=[];
    public List<DoomsdayShot> DoomsdayShots {get;init;}=[];
    public List<ModuleBurnout> ModuleBurnouts { get; init; } = [];
    public List<OverloadRequest> OverloadRequests { get; init; } = [];
    public List<WeaponHeatCycle> WeaponHeatCycles { get; init; } = [];
    public List<ScriptChange> ScriptChanges { get; init; } = [];
    public List<EcmAttempt> EcmAttempts { get; init; } = [];
    public List<ChargeChange> ChargeChanges { get; init; } = [];
    public Dictionary<string,NativeMotionBinding> FittingGraphs { get; init; } = [];
    public Dictionary<string,NativeFighterBinding> NativeFighters { get; init; } = [];
    public Dictionary<string,NativeDroneBinding> NativeDrones { get; init; } = [];
    public List<FighterServiceRecord> FighterServices { get; init; } = [];
    public List<FighterJumpState> FighterJumps { get; init; } = [];
    public List<FighterAbilityStop> FighterAbilityStops { get; init; } = [];
    public List<FighterActivation> FighterActivations { get; init; } = [];
    public List<FighterDamage> FighterDamageHistory { get; init; } = [];
    public List<FighterShieldChange> FighterShieldChanges { get; init; } = [];
    public List<ModeHistoryEntry> ModeHistory { get; init; } = [];
    public List<BombLockbreakAttempt> BombLockbreakAttempts { get; init; } = [];
    public List<BurstJammerAttempt> BurstJammerAttempts { get; init; } = [];
    public List<PhenomenaEmission> PhenomenaEmissions { get; init; } = [];
    public List<DetachedEnergyReceipt> DetachedEnergyDeliveries { get; init; } = [];
    public List<NativeBombLaunch> NativeBombLaunches { get; init; } = [];
    public List<NativeSpoolEntry> NativeSpoolHistory { get; init; } = [];
    public List<MutadaptiveRepairTransition> MutadaptiveRepairHistory { get; init; } = [];
    public List<ReactiveArmorCycle> ReactiveArmorCycles { get; init; } = [];
    public long? TimeLimitUs { get; init; }
    public List<BombState> Bombs { get; init; } = [];
    public List<RepairState> Repairs { get; init; } = [];
    public ulong Seed { get; init; } = 1;
    public long TimeUs { get; set; }
    public long Revision { get; set; }
    public long NextDecisionUs { get; set; }
    public long EventSequence { get; set; }
    public List<ShipState> Ships { get; init; } = [];
    public List<MissileState> Missiles { get; init; } = [];
    public List<EffectState> Effects { get; init; } = [];
    public Dictionary<string, string> Memory { get; init; } = [];
    public Dictionary<string, string> Commands { get; init; } = [];
}
public record CombatEvent(long Sequence, long TimeUs, string Kind, string? SourceId = null,
    string? TargetId = null, string? EntityId = null, double? Amount = null, string? Reason = null, string? CauseId = null,
    EffectRoll? Roll = null, WeaponSample? Weapon = null, ModeTransition? Mode = null, LayeredDamageResult? LayeredDamage = null, RepairOutcome? Repair = null, EnergyOutcome? Energy = null, TurretShot? Turret = null, MissileApplicationResult? MissileApplication = null, BombDamageResult? BombDamage = null, VortonOutcome? Vorton = null, MotionAnchor? Motion = null, NavigationState? Navigation = null, DroneTransition? Drone = null, AmmunitionSpend? Ammunition = null)
{
    public NativeBurstProjectorShot? BurstProjector {get;init;}
    public NativeDefenderActivation? DefenderScan { get; init; }
    public DefenderImpactResult? DefenderImpact { get; init; }
    public Dogma.BreacherPodParameters? BreacherPod {get;init;}
    public BreacherAttachment? BreacherAttachment {get;init;}
    public BreacherTick? BreacherTick {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ScriptDiagnostic? ScriptDiagnostic { get; init; }
    public HackingSession? Hacking {get;init;}
    public StasisProbeState? StasisProbe {get;init;}
    public WarpProbeState? WarpProbe {get;init;}
    public DeployedProbeDamageResult? StasisProbeDamage {get;init;}
    public DeployedProbeDamageAttribution? StasisProbeDamageAttribution {get;init;}
    public DeployedProbeDamageResult? WarpProbeDamage {get;init;}
    public DeployedProbeDamageAttribution? WarpProbeDamageAttribution {get;init;}
    public IReadOnlyList<ProbeSpace>? ProbeChanges {get;init;}
    public DirectionalScanRun? DirectionalScan {get;init;}
    public MiningSurveyRun? MiningSurvey {get;init;}
    public CollectionCycle? Collection {get;init;}
    public CollectionCargoTransfer? CollectionCargo {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CrystalWearSample? CrystalWear { get; init; }
    public JumpCloakRecord? JumpCloak { get; init; }
    public ObservatoryRuntime? Observatory { get; init; }
    public ObservatoryPulseRecord? ObservatoryPulse { get; init; }
    public ObservatoryDeploymentRecord? ObservatoryDeployment { get; init; }
    public CrystalLifecycle? CrystalLifecycle {get;init;}
    public CrystalLedgerEntry? CrystalChange { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SpatialTripState? SpatialTrip { get; init; }
    public BombLockbreakAttempt? BombLockbreak { get; init; }
    public BurstJammerAttempt? BurstJammer { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PhenomenaEmission? Phenomena { get; init; }
    public DetachedEnergyOrigin? DetachedEnergyOrigin { get; init; }
    public DetachedEnergyReceipt? DetachedEnergy { get; init; }
    public BombApplicationResult? BombApplication { get; init; }
    public InterdictionFieldState? InterdictionField { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WarpRequestState? WarpRequest { get; init; }
    public WarpPaymentRecord? WarpPayment { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ThermalDamageRoll? ThermalDamage { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TransportDoomsdayShot? TransportDoomsday {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BeamDoomsdayDelivery? TransportEnergyWave {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BeamDoomsdayShot? BeamDoomsday {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BeamDoomsdayDelivery? BeamDelivery {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DoomsdayShot? Doomsday {get;init;}
    public NaniteRepairJob? NaniteRepair {get;init;}
    public ModuleBurnout? ModuleBurnout { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WeaponHeatCycle? WeaponHeatCycle { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OverloadRequest? OverloadRequest { get; init; }
    public DefenseCapacityChange? DefenseCapacity { get; init; }
    public RechargeTimingChange? RechargeTiming { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ActivationRetry? ActivationFailure { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ScriptChange? ScriptChange { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TargetLockTiming? Targeting { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ChargeChange? ChargeChange { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AmmoCargoTransfer? AmmoCargo { get; init; }
    public FighterTransition? Fighter { get; init; }
    public ShipMicroJumpPlan? ShipJump { get; init; }
    public ModeCycleState? CycleMode { get; init; }
    public BastionCycleState? BastionCycle { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReactiveArmorCycle? ReactiveArmorCycle { get; init; }
    public LockLifecycle? LockLifecycle { get; init; }
    public ReloadLifecycle? ReloadLifecycle { get; init; }
    public FighterJumpState? FighterJump { get; init; }
    public FighterAbilityStop? FighterAbilityStop { get; init; }
    public FighterActivation? FighterActivation { get; init; }
    public FighterDamage? FighterDamage { get; init; }
    public FighterShot? FighterShot { get; init; }
    public FighterAttackResult? FighterAttack { get; init; }
    public FighterServiceRecord? FighterService { get; init; }
    public FighterShieldChange? FighterShieldChange { get; init; }
}
public record Intent
{
    public DirectionalScanRequest? DirectionalScan {get;init;}
    public double? ModuleTargetHitpoints {get;init;}
    public Dictionary<string,string?>? CrystalDestinations { get; init; }
    public long? CrystalInventoryRevision { get; init; }
    public string? CrystalExchangeId { get; init; }
    public string? HackingNodeId {get;init;}
    public string? HackingUtilityId {get;init;}
    public string? DestinationId { get; init; }
    public bool? Overheated { get; init; }
    public string? ScriptKey { get; init; }
    public string? ChargeKey { get; init; }
    public NavigationRequest? Navigation { get; init; }
    public Vec3? Direction { get; init; }
    public Vec3? AimPoint { get; init; }
    public Vec3? EndAimPoint {get;init;}
    public required string Kind { get; init; }
    public required string EntityId { get; init; }
    public required string CommandId { get; init; }
    public long ObservedRevision { get; init; }
    public string? AbilityId { get; init; }
    public string? TargetId { get; init; }
    public Vec3? Velocity { get; init; }
    public string? ModeId { get; init; }
}
public record Observation(long TimeUs, long Revision, string Team, IReadOnlyList<ShipState> OwnedShips,
    IReadOnlyList<Contact> Contacts,IReadOnlyList<RepairState>? PendingRepairs=null,IReadOnlyList<BombContact>? Bombs=null)
{
    public IReadOnlyList<NativeBurstProjectorView> NativeBurstProjectors {get;init;}=[];
    public IReadOnlyList<BreacherView> BreacherAttachments {get;init;}=[];
    public IReadOnlyList<StasisProbeLauncherView> StasisProbeLaunchers {get;init;}=[];
    public IReadOnlyList<WarpProbeLauncherView> WarpProbeLaunchers {get;init;}=[];
    public IReadOnlyList<ProbeLauncherView> ProbeLaunchers {get;init;}=[];
    public HackingView Hacking {get;init;}=new(ScriptSupport.unsupported,null,[],[],0,[]);
    public IReadOnlyList<DirectionalScanView> DirectionalScans {get;init;}=[];
    public IReadOnlyList<MiningSurveyView> MiningSurveys {get;init;}=[];
    public IReadOnlyList<CollectionSiteView> CollectionSites {get;init;}=[];
    public IReadOnlyList<CollectorView> Collectors {get;init;}=[];
    public IReadOnlyList<CollectionResourceHoldView> CollectionResourceHolds {get;init;}=[];
    public IReadOnlyList<SalvageModuleView> SalvageModules {get;init;}=[];
    public IReadOnlyList<MiningModuleView> MiningModules {get;init;}=[];
    public IReadOnlyList<CollectionHoldView> CollectionHolds {get;init;}=[];
    public IReadOnlyList<CollectionCargoTransfer> CollectionTransfers {get;init;}=[];
    public int OmittedCollectionTransfers {get;init;}
    public IReadOnlyList<SharedFuelView> SharedFuel {get;init;}=[];
    public IReadOnlyList<CycleModeView> CycleModes { get; init; } = [];
    public ScriptLifecycleWindow LifecycleFeedback { get; init; } = new(ScriptLifecycles.RetentionLimit,ScriptLifecycles.RetentionCharacters,1,0,[]);
    public ScriptExecutionWindow ExecutionFeedback { get; init; } = new(ScriptExecutions.RetentionLimit,ScriptExecutions.RetentionCharacters,1,0,[]);
    public ScriptFeedbackWindow Feedback { get; init; } = new(ScriptFeedback.RetentionLimit,ScriptFeedback.RetentionCharacters,1,0,[]);
    public IReadOnlyList<CrystalInventoryView> CrystalInventories { get; init; } = [];
    public IReadOnlyList<ShipMicroJumpPlan> ShipJumps { get; init; } = [];
    public IReadOnlyList<FighterJumpState> FighterJumps { get; init; } = [];
    public IReadOnlyList<WarpPreparationView> WarpPreparation { get; init; } = [];
    public IReadOnlyList<WarpDestination> WarpDestinations { get; init; } = [];
    public string? WarpInterceptionPolicy {get;init;}
    public string? CarriedEntityWarpPolicy {get;init;}
    public IReadOnlyDictionary<string,CarrierTransitSnapshot> WarpCarrierTransits {get;init;}=new Dictionary<string,CarrierTransitSnapshot>();
    public IReadOnlyList<LocalWarpDestination> LocalWarpDestinations { get; init; } = [];
    public IReadOnlyList<WarpRequestState> WarpRequests { get; init; } = [];
    public IReadOnlyList<WarpTransitView> WarpTransits { get; init; } = [];
    public RemoteRepairEnvironment? RemoteRepairEnvironment { get; init; }
    public IReadOnlyList<TransportDoomsdayView> TransportDoomsdays {get;init;}=[];
    public IReadOnlyList<TransportWarpGateView> TransportWarpGates {get;init;}=[];
    public IReadOnlyList<BeamDoomsdayView> BeamDoomsdays {get;init;}=[];
    public IReadOnlyList<DoomsdayView> Doomsdays {get;init;}=[];
    public IReadOnlyList<NaniteRepairView> NaniteRepairs {get;init;}=[];
    public const string ContractVersion="controller-observation-v90";
    public string RuleVersion=>ContractVersion;
    public IReadOnlyList<InterdictionEmitterContact> VisibleInterdictionEmitters { get; init; } = [];
    public IReadOnlyList<InterdictionFieldPlan> VisibleInterdictionFields { get; init; } = [];
    public SensorPolicy Sensors { get; init; } = new();
    public IReadOnlyList<WeaponHeatView> WeaponHeat { get; init; } = [];
    public IReadOnlyList<ScriptOptionView> ScriptOptions { get; init; } = [];
    public IReadOnlyList<ScriptChange> PendingScriptChanges { get; init; } = [];
    public IReadOnlyList<ChargeOptionView> ChargeOptions { get; init; } = [];
    public IReadOnlyList<ChargeChange> PendingChargeChanges { get; init; } = [];
    public IReadOnlyList<MissileContact> Missiles { get; init; } = [];
    public StrategyRandomContext? RandomContext { get; init; }
}
public sealed record MissileContact(string Id,string? SourceId,string? TargetId,string Team,Vec3 Position,double Speed,double Hitpoints,long ExpiresAtUs)
{
    public string TargetKind { get; init; } = "ship";
    public string ProjectileKind { get; init; } = "missile";
}
public record Contact(string Id, string Team, Vec3 Position, Vec3 Velocity, double Hitpoints, bool Destroyed,string EntityKind="ship");
public record Decision(string Memory, IReadOnlyList<Intent> Intents, string? Fault = null)
{
    public ScriptDiagnostic? Diagnostic { get; init; }
}
public interface IController { Decision Decide(Observation observation, string memory); }

public static class WorldFactory
{
    public static WorldState Create(Scenario scenario)
    {
        SystemRepairBonuses.Validate(scenario.RemoteRepairEnvironment);
        Hacking.ValidateEnvironment(scenario.HackingEnvironment);Interdiction.ValidatePlans(scenario.InterdictionFields);WarpEntry.ValidatePolicy(scenario.WarpEntry);
        CarriedEntities.ValidatePolicy(scenario.CarriedEntityWarpPolicy);
        SpatialTransit.ValidatePlans(scenario);
        SensorSystem.Validate(scenario.Sensors);
        if(scenario.TimeLimitUs is <=0 or >3600_000_000L)throw new EngineException("SCENARIO_TIME_LIMIT","Optional scenario time limit must be positive and at most one hour.");
        if (scenario.SchemaVersion != 1 || scenario.Profile != "synthetic-v1"
            || scenario.Attributes.Verification != "synthetic")
            throw new EngineException("UNSUPPORTED_PROFILE", "Only explicit synthetic-v1 fixtures are implemented. No EVE accuracy claim.");
        if (scenario.Ships.Count<1||scenario.Ships.Count>CapitalMicroJump.ParticipantLimit(scenario)||scenario.Ships.Select(s => s.Id).Distinct().Count() != scenario.Ships.Count)
            throw new EngineException("INVALID_SCENARIO", "Need 1..32 unique ships, or 1..128 with an explicit native capital-field source.");
        var evaluator = new AttributeEvaluator(scenario.Attributes); evaluator.EvaluateAll();
        double Read(string key, string unit, bool positive = false)
        {
            var q = evaluator.Evaluate(key).Final;
            if (q.Unit != unit) throw new EngineException("UNIT_MISMATCH", $"{key}: expected {unit}.");
            if (q.Value < 0 || (positive && q.Value == 0) || q.Value > (unit=="kg"?1e15:1e9)) throw new EngineException("VALUE_RANGE", key);
            return q.Value;
        }
        var world = new WorldState { CarriedEntityWarpPolicy=scenario.CarriedEntityWarpPolicy,HackingEnvironment=scenario.HackingEnvironment is null?null:Wire.Clone(scenario.HackingEnvironment),HackingModules=Wire.Clone(scenario.HackingModules),HackingSites=(scenario.HackingEnvironment?.Sites??[]).Select(s=>new HackingSiteState(Wire.Clone(s))).ToList(), StasisProbeLaunchers=Wire.Clone(scenario.StasisProbeLaunchers),WarpProbeLaunchers=Wire.Clone(scenario.WarpProbeLaunchers),ProbeLaunchers=Wire.Clone(scenario.ProbeLaunchers),DirectionalScanPolicy=scenario.DirectionalScanPolicy,MiningSurveyPolicy=scenario.MiningSurveyPolicy,SalvageModules=Wire.Clone(scenario.SalvageModules),MiningModules=Wire.Clone(scenario.MiningModules),CollectionHolds=Wire.Clone(scenario.CollectionHolds),CollectionEnvironment=scenario.CollectionEnvironment is null?null:Wire.Clone(scenario.CollectionEnvironment),CollectionSites=NEngine.Core.CollectionSites.Create(scenario.CollectionEnvironment,scenario.Ships.Select(s=>s.Id)),RemoteRepairEnvironment=scenario.RemoteRepairEnvironment is {} environment?environment with{}:null,InterdictionFields=scenario.InterdictionFields.Select(p=>new InterdictionFieldState(Wire.Clone(p))).ToList(),WarpEntry=scenario.WarpEntry is null?null:Wire.Clone(scenario.WarpEntry),Seed = scenario.Seed,TimeLimitUs=scenario.TimeLimitUs,Sensors=scenario.Sensors with{},SpatialTrips=scenario.SpatialTrips.Select(p=>new SpatialTripState(Wire.Clone(p))).ToList() };
        foreach (var ship in scenario.Ships.OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(ship.Id) || string.IsNullOrWhiteSpace(ship.Team)) throw new EngineException("INVALID_ID", "Ship and team identities required.");
            if (ship.Abilities.Count > 32 || ship.Abilities.Select(a => a.Id).Distinct().Count() != ship.Abilities.Count)
                throw new EngineException("DUPLICATE_ABILITY", ship.Id);
            CheckVector(ship.Position); CheckVector(ship.Velocity);
            if ((ship.HitpointsRef is null?0:1)+(ship.Defense is null?0:1)+(ship.Fighter is null?0:1)!=1)
                throw new EngineException("DEFENSE_DEFINITION","Choose scalar, layered, or explicit fighter member defense.");
            if(ship.Fighter is not null)FighterSystem.ValidateSettings(ship.Fighter);
            if(ship.Defense is not null) {
                LayeredDamage.Validate(ship.Defense);
                if(ship.Defense.Destroyed)throw new EngineException("DEFENSE_DEFINITION","Initial hull must be alive.");
            }
            if(ship.PhysicalMotion is not null&&ship.InertiaTimeRef is not null)
                throw new EngineException("MOTION_DEFINITION","Choose physical mass/inertia or a direct response time, not both.");
            var physical=ship.PhysicalMotion is null?null:new PhysicalMotionParameters(Read(ship.PhysicalMotion.MassRef,"kg",true),Read(ship.PhysicalMotion.InertiaModifierRef,"scalar",true));
            var state = new ShipState { Facing=ship.Facing, Id = ship.Id, Team = ship.Team, Position = ship.Position, Velocity = ship.Velocity,
                PhysicalMotion=physical,FighterBay=ship.FighterBay,Fighter=ship.Fighter is null?null:FighterSystem.Create(ship.Fighter),
                CommandedVelocity = ship.Velocity,
                DroneBay=ship.DroneBay is null?null:Wire.Clone(ship.DroneBay),Drone=ship.Drone is null?null:new(ship.Drone),
                InertiaSeconds=physical?.ResponseSeconds??(ship.InertiaTimeRef is null?null:Read(ship.InertiaTimeRef,"s",true)),
                SignatureRadiusMeters=ship.SignatureRadiusRef is null?null:Read(ship.SignatureRadiusRef,"m",true),
                Defense=ship.Defense is null ? null : Wire.Clone(ship.Defense),
                Hitpoints = ship.Fighter?.Members.Sum(m=>m.Defense.TotalHitpoints)??ship.Defense?.TotalHitpoints ?? Read(ship.HitpointsRef!, "hp", true), Capacitor = Read(ship.CapacitorRef, "gj"), MaxSpeed = Read(ship.MaxSpeedRef, "m/s"),
                BaseLockRange = ship.LockRangeRef is null ? 100000 : Read(ship.LockRangeRef, "m", true),
                BaseLockDurationSeconds = ship.LockDurationRef is null ? 1 : Read(ship.LockDurationRef, "s", true),
                Targeting=ship.Targeting is null?null:new(ship.Targeting.RuleVersion,Read(ship.Targeting.ScanResolutionRef,"mm",true)),
                SensorDampeningReceiver=ship.SensorDampeningReceiver,
                SensorStrengths=ship.SensorStrengths,SensorBoostReceiver=ship.SensorBoostReceiver,
                EcmReceiver=ship.EcmReceiver,
                TargetCountLimits=ship.TargetCountLimits,
                EffectImmunities = [.. ship.EffectImmunities],
                EffectResistances = ship.EffectResistanceRefs.ToDictionary(p => p.Key, p => Read(p.Value, "scalar")),
                Modes = ModeSystem.Compile(ship.Modes, key => evaluator.Evaluate(key).Final), CurrentModeId = ship.InitialModeId,InitialModeId=ship.InitialModeId,
                EnergyWarfareMultiplier=ship.EnergyWarfareMultiplier,RemoteAssistance=ship.RemoteAssistance,AmmoCargo=ship.AmmoCargo is null?throw new EngineException("AMMO_CARGO_DEFINITION","Explicit pool dictionary required."):new(ship.AmmoCargo,StringComparer.Ordinal),
                ModeSwitchCooldownUs = ship.ModeSwitchCooldownRef is null ? 0 : checked((long)Math.Round(Read(ship.ModeSwitchCooldownRef, "s", true) * 1e6)) };
            if(state.InertiaSeconds is double inertia)MotionSystem.ValidateTime(inertia);
            if(state.SensorDampeningReceiver is {} sensorReceiver)SensorDampening.Validate(sensorReceiver);
            if(state.SensorStrengths is {} sensors)SensorStrength.Validate(sensors);
            if(state.SensorBoostReceiver is {} boostReceiver)SensorBoosting.Validate(boostReceiver);
            if(state.EcmReceiver is {} ecmReceiver)EcmSystem.Validate(ecmReceiver);
            if(state.TargetCountLimits is {} targetCounts)TargetCounts.Validate(targetCounts);
            if(state.Targeting is {} targeting){TargetLocking.ValidateSettings(targeting);if(ship.LockDurationRef is not null)throw new EngineException("TARGETING_SETTINGS","Choose explicit duration or scan/signature timing, not both.");}
            EnergyWarfare.Validate(state.EnergyWarfareMultiplier);
            if(state.EffectImmunities.Contains(EffectChannel.Propulsion)||state.EffectResistances.ContainsKey(EffectChannel.Propulsion))
                throw new EngineException("PROPULSION_DEFENSE","Intrinsic propulsion has no generic chance/resistance channel; explicit inhibiting actions require their own rules.");
            if(ship.CapacitorRecharge is not null)state.CapacitorRecharge=ResourceSystem.Create(ship.CapacitorRecharge,state.Capacitor);
            if(ship.ShieldRecharge is not null) {
                if(state.Defense is null||ship.ShieldRecharge.Capacity!=state.Defense.Layers[0].Capacity)
                    throw new EngineException("SHIELD_RECHARGE","Shield recharge requires a matching explicit layer capacity.");
                state.ShieldRecharge=ResourceSystem.Create(ship.ShieldRecharge,state.Defense.Layers[0].Hitpoints);
            }
            if (state.BaseLockDurationSeconds is < .001 or > 3600 || state.EffectImmunities.Any(c => !Enum.IsDefined(c))
                || state.EffectResistances.Any(p => !Enum.IsDefined(p.Key) || p.Value > 1))
                throw new EngineException("EFFECT_DEFENSE", ship.Id);
            if (ship.Modes.Count == 0 && (ship.InitialModeId is not null || ship.ModeSwitchCooldownRef is not null))
                throw new EngineException("MODE_DEFINITION", "Mode metadata requires available modes.");
            ModeSystem.ValidateInitial(state);RemoteRepairMath.ValidateReceiver(state.RemoteAssistance);
            foreach (var a in ship.Abilities.OrderBy(a => a.Id, StringComparer.Ordinal))
            {
                if((a.Mechanism=="defender")!=(a.Defender is not null))throw new EngineException("DEFENDER_DEFINITION","Dedicated interception mechanism and source parameters required together.");
                if(a.Defender is not null)NativeDefender.ValidateParameters(a.Defender);
                if((a.Mechanism=="breacherPod")!=(a.Breacher is not null))throw new EngineException("BREACHER_DEFINITION","Dedicated pod mechanism and source parameters required together.");
                if(a.Breacher is not null)NativeBreacherPod.ValidateParameters(a.Breacher);
                if(!Mechanisms.IsDamage(a.Mechanism) && a.DamageProfile is not null)
                    throw new EngineException("DAMAGE_PROFILE","Non-damaging effects cannot carry weapon damage profiles.");
                if(Mechanisms.IsDamage(a.Mechanism) && (scenario.Ships.Any(s=>s.Defense is not null||s.Fighter is not null)||a.Mechanism=="bomb"
                    ||a.Mechanism=="pulse"&&scenario.Ships.Any(s=>s.Abilities.Any(b=>b.Mechanism=="bomb"))) && a.DamageProfile is null)
                    throw new EngineException("DAMAGE_PROFILE","All damaging abilities require explicit damage profiles when any ship has layered defense.");
                if (!Mechanisms.Known.Contains(a.Mechanism)) throw new EngineException("MECHANISM_UNSUPPORTED", a.Mechanism);
                if((a.Mechanism=="vorton")!=(a.Vorton is not null))throw new EngineException("VORTON_DEFINITION","Vorton settings belong only to vorton mechanism.");
                var vorton=a.Vorton is null?null:new VortonSettings(Read(a.Vorton.ArcRadiusRef,"m"),a.Vorton.MaximumSecondaryTargets,a.Vorton.SecondaryPolicy,
                    new(Read(a.Vorton.Application.ExplosionRadiusRef,"m",true),Read(a.Vorton.Application.ExplosionVelocityRef,"m/s",true),Read(a.Vorton.Application.ReductionExponentRef,"scalar",true))){NativeReceiverRequired=a.Vorton.NativeReceiverRequired};
                if(vorton is not null)VortonSystem.Validate(vorton);
                if((a.Mechanism=="bomb")!=(a.Bomb is not null))throw new EngineException("BOMB_DEFINITION","Bomb payload belongs only to bomb mechanism.");
                var bomb=a.Bomb is null?null:new BombSettings(Read(a.Bomb.SpeedRef,"m/s",true),checked((long)Math.Round(Read(a.Bomb.FuseRef,"s",true)*1e6)),
                    Read(a.Bomb.HitpointsRef,"hp",true),a.Bomb.Resonances,BombSystem.Direction(a.Bomb.Direction)){Body=a.Bomb.Body is null?null:Wire.Clone(a.Bomb.Body)};
                if(bomb is not null)BombSystem.Validate(bomb);
                if(a.Turret is not null&&a.Mechanism is not ("direct" or "spool"))throw new EngineException("TURRET_MECHANISM","Turret application belongs to direct or spool weapons.");
                var turret=a.Turret is null?null:new TurretSettings(Read(a.Turret.TrackingRef,"scalar",true),Read(a.Turret.SignatureResolutionRef,"m",true),Read(a.Turret.FalloffRef,"m"));
                if(turret is not null)TurretMath.Validate(turret);
                if(a.MissileApplication is not null&&a.Mechanism!="missile")throw new EngineException("MISSILE_APPLICATION_MECHANISM","Missile application belongs only to missile weapons.");
                var application=a.MissileApplication is null?null:new MissileApplicationSettings(Read(a.MissileApplication.ExplosionRadiusRef,"m",true),
                    Read(a.MissileApplication.ExplosionVelocityRef,"m/s",true),Read(a.MissileApplication.ReductionExponentRef,"scalar",true));
                if(application is not null)MissileMath.Validate(application);
                if((a.Mechanism=="fighterJump")!=(a.FighterJump is not null))throw new EngineException("FIGHTER_JUMP","Jump definition belongs to its dedicated mechanism.");
                if((a.Mechanism=="fighterAttack")!=(a.FighterAttack is not null)||a.FighterAttack is not null&&state.Fighter is null)
                    throw new EngineException("FIGHTER_ATTACK","Fighter attack parameters belong only to a fighter primary attack.");
                var fighterAttack=a.FighterAttack is null?null:new FighterAttackSettings(new(Read(a.FighterAttack.Application.ExplosionRadiusRef,"m",true),
                    Read(a.FighterAttack.Application.ExplosionVelocityRef,"m/s",true),Read(a.FighterAttack.Application.ReductionExponentRef,"scalar",true)),Read(a.FighterAttack.FalloffRef,"m")){ReceiverAttributeId=a.FighterAttack.ReceiverAttributeId};
                if(fighterAttack is not null)FighterAttackMath.Validate(fighterAttack);
                if((a.Mechanism=="repair")!=(a.Repair is not null))throw new EngineException("REPAIR_DEFINITION","Repair payload belongs only to repair mechanism.");
                if((a.Mechanism=="energy")!=(a.Energy is not null))throw new EngineException("ENERGY_DEFINITION","Energy payload belongs only to energy mechanism.");
                var energy=a.Energy is null?null:new EnergyPayload(a.Energy.Operation,a.Energy.Condition,Read(a.Energy.AmountRef,"gj",true),a.Energy.FalloffRef is null?null:Read(a.Energy.FalloffRef,"m"));
                if(energy is not null) {
                    EnergySystem.ValidatePayload(energy);
                    if(energy.FalloffMeters is double energyFalloff)_=EnergyRange.Maximum(Stat("range","m"),energyFalloff);
                    if(state.CapacitorRecharge is null&&!NativeFighterNeutralization.Capacitorless(ship.NativeFighter,state,energy))throw new EngineException("ENERGY_DEFINITION","Energy source requires explicit capacitor capacity and recharge.");
                }
                var repair=a.Repair is null ? null : new RepairPayload(a.Repair.Layer,a.Repair.Targeting,a.Repair.Timing,Read(a.Repair.AmountRef,"hp",true),a.Repair.AmountSampling,
                    a.Repair.FalloffRef is null?null:Read(a.Repair.FalloffRef,"m"));
                if(repair is not null) {
                    RepairSystem.ValidatePayload(repair);
                    if(state.Fighter is not null)throw new EngineException("FIGHTER_ABILITY","Fighter member repairs require an explicit member repair policy and are not supported yet.");
                    if(repair.Targeting=="self"&&state.Defense is null)throw new EngineException("REPAIR_DEFINITION","Self repair requires layered defense.");
                }
                if (a.Ammo is < 0 or > 100000) throw new EngineException("AMMO_RANGE", a.Id);
                var reload=a.Reload is null?null:new ReloadSettings(a.Reload.Capacity,checked((long)Math.Round(Read(a.Reload.DurationRef,"s",true)*1e6)),a.Reload.Automatic,a.Reload.CargoKey);
                if(reload is not null)ReloadSystem.ValidateDefinition(reload,a.Ammo,a.Reload!.Reserve);
                AmmunitionSystem.ValidateDefinition(a.AmmoPerActivation,a.Ammo,reload);
                if (a.Mechanism == "spool" ? a.Spool is null : a.Spool is not null)
                    throw new EngineException("SPOOL_DEFINITION", "Spool settings are required only for the spool mechanism.");
                var spool = a.Spool is null ? null : new SpoolSettings(Read(a.Spool.StepPercentRef, "scalar", true), Read(a.Spool.MaximumBonusPercentRef, "scalar", true));
                if (spool is not null && (spool.StepPercent > 1000 || spool.MaximumBonusPercent > 1000 || spool.MaximumBonusPercent / spool.StepPercent > 100000))
                    throw new EngineException("SPOOL_RANGE", a.Id);
                if (a.Effects.Count > 16 || a.Effects.Select(e => e.Id).Distinct().Count() != a.Effects.Count
                    || (a.Mechanism is "effect" or "selfEffect" or "commandBurst" or "phenomena" ? a.Effects.Count == 0 : a.Effects.Count != 0))
                    throw new EngineException("EFFECT_DEFINITION", "Only the effect mechanism accepts nonempty effect payloads.");
                double Stat(string name, string unit, bool positive = false) => Read(a.Stats.GetValueOrDefault(name)
                    ?? throw new EngineException("MISSING_STAT", $"{a.Id}/{name}"), unit, positive);
                var cycle = checked((long)Math.Round(Stat("cycle", "s", true) * 1e6));
                if (cycle < 1000 || cycle > 3600_000_000L) throw new EngineException("CYCLE_RANGE", a.Id);
                if(a.Effects.Count(e=>e.Channel==EffectChannel.Propulsion)>1)
                    throw new EngineException("PROPULSION_DEFINITION","An ability can carry only one propulsion payload.");
                var effects = a.Effects.Select(e => {
                    if (string.IsNullOrWhiteSpace(e.Id) || e.Id.Length > 80 || !Enum.IsDefined(e.Channel)
                        || (ActionConstraintSystem.Binary(e.Channel)||e.Channel is EffectChannel.Propulsion or EffectChannel.WarpScrambleStatus or EffectChannel.WarpStabilization or EffectChannel.InterdictionNullification or EffectChannel.InterdictionEmission or EffectChannel.ModuleActivationBlock ? e.PercentRef is not null || e.StackingGroup is not null : e.PercentRef is null)
                        ||(e.Channel==EffectChannel.Propulsion)!=(e.Propulsion is not null)
                        || (e.StackingGroup is not null && (e.StackingGroup.Length > 80 || string.IsNullOrWhiteSpace(e.StackingGroup))))
                        throw new EngineException("EFFECT_DEFINITION", e.Id);
                    if((e.Channel is EffectChannel.WarpScrambleStatus or EffectChannel.WarpStabilization)!=(e.WarpStrengthRef is not null))throw new EngineException("WARP_DISRUPTION_PAYLOAD","Typed source reference required only on warp status.");
                    if(e.DurationMode is not ("fixed" or "paid_cycle" or "fighter_ability" or "paid_duration")
                        ||(e.DurationMode is "paid_cycle" or "fighter_ability" or "paid_duration")!=(a.Mechanism=="selfEffect"||e.IntrinsicSourceRestriction&&a.Mechanism=="effect")
                        ||e.DurationMode=="fighter_ability"&&(a.FighterAbility is null||a.FighterAbility.BusyDurationUs<=0||e.DurationRef is not null)
                        ||e.DurationMode=="paid_cycle"&&e.DurationRef is not null||e.DurationMode is "fixed" or "paid_duration"&&e.DurationRef is null
                        ||e.DurationMode=="paid_duration"&&e.Channel is not (EffectChannel.WarpStabilization or EffectChannel.InterdictionNullification))
                        throw new EngineException("EFFECT_DURATION","Use paid_cycle, fighter_ability, or a dedicated stabilizer paid_duration; remote effects require fixed durationRef.");
                    var duration = e.DurationMode=="fighter_ability"?a.FighterAbility!.BusyDurationUs/1e6:e.DurationMode=="paid_cycle"?cycle/1e6:Read(e.DurationRef!, "s", true); var chance = Read(e.ChanceRef, "scalar");
                    if(a.Mechanism=="selfEffect"&&(e.Channel is EffectChannel.Ecm or EffectChannel.MwdInhibit or EffectChannel.FighterJumpInhibit||chance!=1||e.MaintainRange))
                        throw new EngineException("SELF_EFFECT","Self effects require certain application, no ECM and no range maintenance.");
                    if(a.Mechanism=="selfEffect"&&EffectSystem.DefenseAttribute(e.Channel) is not null&&state.Defense is null&&state.Fighter is null)
                        throw new EngineException("SELF_EFFECT","Self resistance modifiers require layered defense.");
                    if(a.Mechanism=="selfEffect"&&e.Channel==EffectChannel.SignatureRadius&&state.SignatureRadiusMeters is null)
                        throw new EngineException("SELF_EFFECT","Self signature effects require an explicit base signature.");
                    if(a.Mechanism=="selfEffect"&&e.Channel is EffectChannel.Mass or EffectChannel.InertiaModifier&&state.PhysicalMotion is null)
                        throw new EngineException("SELF_EFFECT","Mass/inertia effects require an explicit physical motion model.");
                    PropulsionSettings? propulsion=null;
                    if(e.Propulsion is {} prop){
                        if(a.Mechanism!="selfEffect"||state.PhysicalMotion is null||prop.Kind=="microwarpdrive"&&(state.SignatureRadiusMeters is null||prop.SignatureBonusPercentRef is null))
                            throw new EngineException("PROPULSION_DEFINITION","Propulsion requires a self paid cycle, physical motion, and explicit MWD signature parameters.");
                        propulsion=new(prop.Kind,Read(prop.MassAdditionRef,"kg"),Read(prop.ThrustRef,"scalar",true),Read(prop.SpeedBonusPercentRef,"scalar",true),
                            prop.SignatureBonusPercentRef is null?0:Read(prop.SignatureBonusPercentRef,"scalar"));
                        PropulsionSystem.Validate(propulsion);
                    }
                    var percent = e.PercentRef is null ? 0 : evaluator.Evaluate(e.PercentRef).Final.Value;
                    if(e.RemoteSensorBoost&&(a.Mechanism!="effect"||e.SensorDampening||!(e.Channel is EffectChannel.LockRange or EffectChannel.ScanResolution||SensorStrength.Manages(e.Channel))||percent<0))throw new EngineException("SENSOR_BOOST_EFFECT","Remote sensor assistance requires nonnegative sensor channels and a distinct family.");
                    if(SensorStrength.Manages(e.Channel)&&a.Mechanism=="selfEffect"&&state.SensorStrengths is null)throw new EngineException("TARGET_SENSOR_STRENGTH_REQUIRED","Self sensor effect requires explicit sensors.");
                    if(e.SensorDampening&&(a.Mechanism!="effect"||e.Channel is not (EffectChannel.LockRange or EffectChannel.ScanResolution)||percent>0))throw new EngineException("SENSOR_DAMPENING_EFFECT","Sensor receiver applies only to remote nonpositive sensor dampening channels.");
                    if(RechargeTimingSystem.Attribute(e.Channel) is not null&&(percent<=-100||a.Mechanism=="selfEffect"&&RechargeTimingSystem.TargetFailure(state,e.Channel) is not null))
                        throw new EngineException("RECHARGE_TIMING","Recharge time effects require a positive duration and an explicit positive-capacity self resource.");
                    if (e.PercentRef is not null && evaluator.Evaluate(e.PercentRef).Final.Unit != "scalar")
                        throw new EngineException("UNIT_MISMATCH", e.PercentRef);
                    if (duration is < .001 or > 3600 || chance > 1 || !CommandBursts.ValidValue(e.CommandBurst,percent))
                        throw new EngineException("EFFECT_RANGE", e.Id);
                    if (e.Channel == EffectChannel.LockDuration && percent <= -100) throw new EngineException("EFFECT_RANGE", "Lock duration cannot be zero.");
                    if(e.Channel==EffectChannel.ScanResolution&&(percent<=-100||a.Mechanism=="selfEffect"&&state.Targeting is null))throw new EngineException("EFFECT_RANGE","Scan resolution requires a positive rate and an admitted self targeting model.");
                    if(e.Channel==EffectChannel.SignatureRadius&&percent<=-100)throw new EngineException("EFFECT_RANGE","Signature cannot be zero.");
                    if(e.Channel is EffectChannel.Mass or EffectChannel.InertiaModifier&&percent<=-100)
                        throw new EngineException("EFFECT_RANGE","Mass and inertia must remain positive.");
                    if(e.Channel is EffectChannel.TurretTracking or EffectChannel.MissileExplosionRadius or EffectChannel.MissileExplosionVelocity or EffectChannel.MissileFlightSpeed or EffectChannel.MissileFlightTime && percent<=-100)
                        throw new EngineException("EFFECT_RANGE","Application tracking/radius/velocity cannot be zero.");
                    var payload=new EffectPayload(e.Id, e.Channel, checked((long)Math.Round(duration * 1e6)), chance, percent, e.StackingGroup, e.MaintainRange,e.DurationMode,propulsion,
                        a.EffectFalloffRef is null?null:Read(a.EffectFalloffRef,"m"));
                    payload=payload with{CommandBurst=e.CommandBurst,IntrinsicSourceRestriction=e.IntrinsicSourceRestriction,FighterSupportControl=e.FighterSupportControl,FighterInterception=e.FighterInterception,FocusedInterdiction=e.FocusedInterdiction,Emitter=e.Emitter,BubbleImmunity=e.BubbleImmunity,Scrambler=e.Scrambler,ModuleBlock=e.ModuleBlock,WarpStrength=e.WarpStrengthRef is null?null:e.Channel==EffectChannel.WarpStabilization?WarpStabilizer.Strength(evaluator.Evaluate(e.WarpStrengthRef).Final.Unit=="scalar"?evaluator.Evaluate(e.WarpStrengthRef).Final.Value:throw new EngineException("UNIT_MISMATCH",e.WarpStrengthRef)):WarpDisruption.Strength(Read(e.WarpStrengthRef,"scalar",true)),LocalWeaponBoost=e.LocalWeaponBoost,LocalSensorBoost=e.LocalSensorBoost,SensorDampening=e.SensorDampening,RemoteSensorBoost=e.RemoteSensorBoost,RemoteTrackingBoost=e.RemoteTrackingBoost,
                        Ecm=e.Ecm is null?null:new(new(Read(e.Ecm.RadarRef,"scalar"),Read(e.Ecm.LadarRef,"scalar"),Read(e.Ecm.MagnetometricRef,"scalar"),Read(e.Ecm.GravimetricRef,"scalar")),Read(e.Ecm.FalloffRef,"m"))};
                    SourceCycleRestriction.Validate(payload);CommandBursts.Validate(payload);
                    if((a.Mechanism is "commandBurst" or "phenomena")!=(payload.CommandBurst is not null))throw new EngineException("COMMAND_BURST_DEFINITION","Burst and phenomena mechanisms must contain exclusively typed buffs.");
                    if((a.Mechanism=="phenomena")!=(payload.CommandBurst?.Policy==NativePhenomena.Policy))throw new EngineException("NATIVE_PHENOMENA_DEFINITION","Phenomena descriptors require their dedicated native source mechanism.");
                    if(e.IntrinsicSourceRestriction&&a.Mechanism!="effect")throw new EngineException("SOURCE_RESTRICTION_DEFINITION","Composite source restriction requires a targeted effect ability.");
                    NativeInterdictionEmitter.ValidatePayload(payload);NativeNullifier.ValidatePayload(payload);ModuleActivationBlocks.ValidatePayload(payload);WarpDisruption.ValidatePayload(payload);RangedEffects.Validate(payload);EcmSystem.ValidatePayload(payload);LocalSensorBoosting.ValidatePayload(payload);LocalWeaponBoosting.ValidatePayload(payload);RemoteTrackingBoosting.ValidatePayload(payload);return payload;
                }).ToList();
                if(effects.Any(e=>e.IntrinsicSourceRestriction)&&(!effects.Any(e=>!e.IntrinsicSourceRestriction)||effects.Count(e=>e.IntrinsicSourceRestriction)!=1))throw new EngineException("SOURCE_RESTRICTION_DEFINITION","Exactly one source restriction and at least one target payload required.");
                if(effects.Any(e=>e.LocalWeaponBoost)&&(a.Mechanism!="selfEffect"||effects.Any(e=>!e.LocalWeaponBoost)))throw new EngineException("WEAPON_COMPUTER_PAYLOAD","Computer ability requires only intrinsic self effects.");
                if(effects.Any(e=>e.LocalSensorBoost)&&(a.Mechanism!="selfEffect"||effects.Any(e=>!e.LocalSensorBoost)))throw new EngineException("LOCAL_SENSOR_PAYLOAD","Local sensor ability must contain only intrinsic self effects.");
                if(effects.Any(e=>e.Ecm is not null)&&(a.Mechanism!="effect"||effects.Count!=1))throw new EngineException("ECM_PAYLOAD","ECM ability must contain one dedicated remote payload.");
                if(a.EffectFalloffRef is not null){
                    if(a.Mechanism!="effect"||effects.Count==0)throw new EngineException("RANGED_EFFECT_DEFINITION","Falloff belongs to a maintained remote effect ability.");
                    _=RangedEffects.Maximum(Stat("range","m"),effects[0].FalloffMeters!.Value);
                }
                if((a.Mechanism=="burstJammer")!=(a.BurstJammer is not null))throw new EngineException("BURST_JAMMER_DEFINITION","Dedicated burst mechanism and strengths required together.");
                var burstJammer=a.BurstJammer is null?null:new EcmSettings(new(Read(a.BurstJammer.RadarRef,"scalar"),Read(a.BurstJammer.LadarRef,"scalar"),Read(a.BurstJammer.MagnetometricRef,"scalar"),Read(a.BurstJammer.GravimetricRef,"scalar")),Read(a.BurstJammer.FalloffRef,"m"));
                if(burstJammer is not null)NativeBurstJammer.ValidateSettings(burstJammer);
                state.Abilities.Add(new() { ReactiveArmor=a.ReactiveArmor,ReactiveArmorProgress=a.ReactiveArmor is {} reactive?new(){Resistances=reactive.InitialResistances}:null,MutadaptiveRepair=a.MutadaptiveRepair,MutadaptiveProgress=a.MutadaptiveRepair is null?null:new(),AncillaryRepair=a.AncillaryRepair,Defender=a.Defender is null?null:Wire.Clone(a.Defender),AutoTargetingPolicy=a.AutoTargetingPolicy,Breacher=a.Breacher is null?null:Wire.Clone(a.Breacher),BurstJammer=burstJammer,Crystal=a.Crystal is null?null:Wire.Clone(a.Crystal),CrystalWear=CrystalRuntime.Initialize(a),Id = a.Id, Mechanism = a.Mechanism, Vorton=vorton, Bomb=bomb,BombDirection=bomb?.InitialDirection, MissileApplication=application, Turret=turret, Repair=repair, Energy=energy, DamageProfile=a.DamageProfile?.Normalize(), Damage = Mechanisms.IsDamage(a.Mechanism) ? Stat("damage", "hp") : 0, Effects = effects, SpoolSettings = spool,
                    CycleUs = cycle, CapacitorCost = Stat("capacitorCost", "gj"), Range = Stat("range", "m"), Ammo = a.Ammo,
                    CycleMode=a.CycleMode,Bastion=a.Bastion,ShipJump=a.ShipJump,FighterAttack=fighterAttack,FighterAbility=a.FighterAbility,FighterJump=a.FighterJump is null?null:new(Read(a.FighterJump.DistanceRef,"m",true)){
                        SignatureBonusPercent=a.FighterJump.SignatureBonusPercentRef is null?0:Read(a.FighterJump.SignatureBonusPercentRef,"scalar")},ReloadSettings=reload,Reload=new(){Reserve=a.Reload?.Reserve??0},AmmoPerActivation=a.AmmoPerActivation,
                    MissileSpeed = a.Mechanism is "missile" or "breacherPod" or "defender" ? Stat("missileSpeed", "m/s", true) : 0,
                    MissileSignatureRadiusMeters=(a.Mechanism is "missile" or "breacherPod" or "defender")&&a.Stats.ContainsKey("missileSignature")?Stat("missileSignature","m",true):null,
                    MissileHp = a.Mechanism is "missile" or "breacherPod" or "defender" ? Stat("missileHp", "hp", true) : 0,
                    FlightLifetimeUs = a.Mechanism is "missile" or "breacherPod" or "defender" ? checked((long)Math.Round(Stat("flightLifetime", "s", true) * 1e6)) : 0 });
            }
            if(ship.FittingGraph is null&&state.Abilities.Any(a=>a.Effects.Any(e=>e.FocusedInterdiction is not null)))throw new EngineException("HIC_NATIVE_SOURCE_REQUIRED","Focused source must retain its fitted graph.");
            if(ship.FittingGraph is null&&state.Abilities.Any(a=>CapitalMicroJump.Field(a.ShipJump)))throw new EngineException("SHIP_MJD_NATIVE_SOURCE","Capital field policy requires its native source graph.");
            ShipMicroJumpRuntime.ValidateDefinition(state);
            BastionRuntime.ValidateDefinition(ship.FittingGraph,state);
            CycleModeRuntime.ValidateDefinition(ship.FittingGraph,state);
            if(state.Abilities.Any(CycleModeRuntime.IsMode))world.ModeResourceAccounts.Add(state.Id,ModePayments.Create(ship.ModeFuel));
            else if(ship.ModeFuel.Count!=0)throw new EngineException("MODE_FUEL_WITHOUT_MODE","Fuel pool requires a registered mode.");
            AmmoCargoSystem.ValidateDefinition(state);
            if(ship.FittingGraph is null&&state.Abilities.Any(NativeAncillaryRepair.Is))throw new EngineException("NATIVE_ANCILLARY_BINDING","Ancillary fuel payment requires its retained native graph.");
            if(ship.FittingGraph is null&&state.Abilities.Any(NativeMutadaptiveRepair.Is))throw new EngineException("NATIVE_MUTADAPTIVE_BINDING","Completed-cycle repair requires its retained native graph.");
            if(ship.FittingGraph is null&&state.Abilities.Any(NativeReactiveArmor.Is))throw new EngineException("NATIVE_REACTIVE_ARMOR_BINDING","Reactive armor requires its retained native graph.");
            if(ship.FittingGraph is null&&state.Abilities.Any(a=>a.Mechanism=="burstProjector"))throw new EngineException("NATIVE_BURST_PROJECTOR_BINDING","Delayed projectors require their retained native source graph.");
            if(ship.FittingGraph is null&&state.Abilities.Any(NativeDefender.Is))throw new EngineException("DEFENDER_NATIVE_BINDING","Interception requires the retained source-qualified native graph.");
            if(ship.FittingGraph is null&&state.Abilities.Any(a=>a.AutoTargetingPolicy is not null))throw new EngineException("AUTO_TARGETING_NATIVE_BINDING","Automatic acquisition requires native missile sources.");
            if(ship.FittingGraph is null&&state.Abilities.Any(NativeVorton.Is))throw new EngineException("NATIVE_VORTON_BINDING","Native Vorton requires its source graph.");
            if(ship.FittingGraph is null&&state.Abilities.Any(a=>a.Bomb?.Body is {} body
                &&(ship.Fighter is null||ship.NativeFighter is not null&&ship.NativeFighter.Experiment.Policy!=NativeFighterRuntime.BombPolicy||body.Defense.Provenance is not null)))
                throw new EngineException("NATIVE_BOMB_BINDING","Sourced layered bomb bodies require their native registry; only explicitly authored fighter bodies may omit provenance.");
            if(ship.FittingGraph is null&&state.Abilities.Any(a=>a.Breacher is not null||a.Effects.Any(e=>e.Channel==EffectChannel.BreacherReceived)))throw new EngineException("BREACHER_NATIVE_BINDING","Pod and breach-control abilities require native source bindings.");
            if(ship.FittingGraph is {} binding){state=state with{TargetCountLimits=NativeMotionGraph.Validate(binding,state)};NativeChargeRegistries.Validate(binding,state);NativeScriptRegistries.Validate(binding,state);WeaponOverload.Initialize(binding,state);NativeEmergencyHull.Initialize(binding,state);NativeBreachControl.Initialize(binding,state);world.FittingGraphs.Add(ship.Id,Wire.Clone(binding));}
            NativeCloaking.Initialize(ship.FittingGraph,state);
            NativeJumpCloaking.Initialize(scenario,ship,state);
            NativeObservatories.Initialize(ship,state);
            world.Ships.Add(state); world.Memory.TryAdd(ship.Team, "{}");
            CrystalSwitching.Initialize(world,state);
            if(ship.NativeFighter is {} fighterBinding){NativeFighterRuntime.ValidateDefinition(scenario,ship);world.NativeFighters.Add(ship.Id,Wire.Clone(fighterBinding));}
            if(ship.NativeDrone is {} droneBinding)world.NativeDrones.Add(ship.Id,Wire.Clone(droneBinding));
        }
        DirectionalScanning.ValidateDefinition(world);MiningSurvey.ValidateDefinition(world);CollectionCargo.ValidateDefinitions(world);MiningModules.Validate(world);SalvageModules.Validate(world);CollectionStorage.Validate(world);
        CommandBursts.ValidateDefinitions(world);NativeCommandBurst.ValidateWorld(world);
        NativeDroneRuntime.Validate(world);
        NativeObservatories.ValidateDefinitions(world);
        SystemRepairBonuses.ValidateWorld(world);
        var crystalIds=world.Ships.SelectMany(s=>s.CrystalLedger is {} ledger?ledger.Schedule.Inventory.Items.Keys:s.Abilities.Where(a=>a.Crystal is not null).Select(a=>a.Crystal!.Id)).ToArray();
        if(crystalIds.Distinct(StringComparer.Ordinal).Count()!=crystalIds.Length)throw new EngineException("CRYSTAL_INSTANCE_DUPLICATE","A physical crystal cannot occupy more than one turret.");
        FighterSystem.ValidateDefinitions(world);
        foreach (var ship in world.Ships)
            if (ship.Velocity.Length() > EffectSystem.Query(world, ship.Id).MaxSpeed) throw new EngineException("SPEED_LIMIT", ship.Id);
        DroneSystem.ValidateDefinitions(world);DroneSystem.Reconcile(world);FighterSystem.Reconcile(world);
        EffectSystem.Reconcile(world);
        foreach(var trip in world.SpatialTrips.Where(t=>t.Plan.NativePayment))_=NativeWarpPayment.Sample(world,trip.Plan.ShipId,1);
        foreach(var trip in world.SpatialTrips.Where(t=>t.Plan.NativeTravelDistanceMeters is not null))_=NativeWarpTravel.Sample(world,trip.Plan,1,false);
        Doomsdays.Initialize(world,scenario);
        BeamDoomsdays.Initialize(world,scenario);
        TransportDoomsdays.Initialize(world,scenario);
        if(world.BeamDoomsdayBindings.Values.Any(b=>b.Experiment.ReceiverPolicy is not null))CommandBursts.ValidateDefinitions(world);NativeCommandBurst.ValidateWorld(world);
        NaniteRepairSystem.Initialize(world,scenario);
        NEngine.Core.BattleFuelAccounts.Initialize(world,scenario);
        DirectionalScanning.ValidateDefinition(world);MiningSurvey.ValidateDefinition(world);CollectionCargo.ValidateDefinitions(world);
        if(ModeEventHistory.Required(world))world.ModeEventJournal=new();
        ProbeRuntime.ValidateDefinition(world);WarpProbes.ValidateDefinition(world);StasisProbes.ValidateDefinition(world);Hacking.Validate(world,world);
        if(NEngine.Core.WorldReplay.Required(world))world.ReplayJournal=new();
        return world;
    }
    public static void CheckVector(Vec3 v)
    {
        foreach (var n in new[] { v.X, v.Y, v.Z })
            if (!double.IsFinite(n) || Math.Abs(n) > 1e9) throw new EngineException("INVALID_VECTOR", "Vector must be finite and bounded.");
    }
}
