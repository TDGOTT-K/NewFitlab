using System.Text.Json;
using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ScriptValueState>))]
public enum ScriptValueState { known, unknown, notApplicable }
[JsonConverter(typeof(JsonStringEnumConverter<ScriptSupport>))]
public enum ScriptSupport { supported, unsupported, unknown }
[JsonConverter(typeof(JsonStringEnumConverter<ScriptAvailabilityState>))]
public enum ScriptAvailabilityState { ready, blocked, unknown }

public sealed record ScriptNumber(ScriptValueState State,double? Value,string? ReasonCode)
{
    public static ScriptNumber Known(double value)=>new(ScriptValueState.known,value,null);
    public static ScriptNumber Read(double? value,string reason)=>value is double number?Known(number):new(ScriptValueState.unknown,null,reason);
}
public sealed record ScriptAvailability(ScriptAvailabilityState State,string ReasonCode);
public sealed record ScriptFacing(ScriptValueState State,Vec3? UnitVector,string? RuleVersion,string? ReasonCode);
public sealed record ScriptShipJump(long ActivationSequence,string EntityId,string AbilityId,string Status,long StartedAtUs,long DueAtUs,
    long? EndedAtUs,long? EndSequence,long? CauseEventSequence,long? ReactivationReadyAtUs,string? ReasonCode,string? BlockerEffectId,Vec3? PositionBeforeMeters,Vec3? PositionAfterMeters,
    Vec3? CompletionHeadingUnitVector,Vec3? RetainedVelocityMetersPerSecond)
{
    public GroupMicroJumpSettings? GroupSettings { get; init; }
    public GroupMicroJumpResult? GroupResult { get; init; }
}
public sealed record ScriptShipJumpWindow(int RetentionLimit,int OmittedCount,IReadOnlyList<ScriptShipJump> Records);
public sealed record ScriptMicroJumpCapability(string Policy,double DistanceMeters,long PreparationUs,long ReactivationDelayUs,
    GroupMicroJumpSettings? Group,ScriptSupport ProbePassengers,ScriptSupport WarpProbePassengers,ScriptSupport StasisProbePassengers);
public sealed record ScriptAbilityReload(ScriptSupport Support,string ReasonCode,int? CapacityRounds,bool? Automatic,long? StartedAtUs,long? DueAtUs)
{
    public ScriptReloadInventory? Inventory {get;init;}
}
public sealed record ScriptBurstJammerCapability(string Policy,SensorStrengths Strengths,string RecipientPolicy,string ResolutionPolicy);
public sealed record ScriptFighterEcmCapability(string Policy,ScriptNumber SourceCapacitorCostGJ,ScriptNumber ExperimentalCapacitorCostGJ,
    SensorStrengths PerMemberStrengths,SensorStrengths SampledStrengths,int LivingMembers,double FalloffMeters,string StrengthPolicy,string RollPolicy);
public sealed record ScriptEmergencyHullCapability(string Policy,bool Used,long? ScheduledBurnoutAtUs,bool BurnedOut);
public sealed record ScriptBreacherCapability(string Policy,Dogma.BreacherPodParameters Parameters,string DamagePolicy,string ActivationPolicy);
public sealed record ScriptAutoTargetingCapability(string Policy,ScriptNumber MaximumAcquisitionRangeMeters,string EligibilityPolicy,string SelectionPolicy);
public sealed record ScriptDefenderCapability(string Policy,Dogma.DefenderParameters Parameters,long LaunchedProjectiles,
    string EligibilityPolicy,string SelectionPolicy,string SettlementPolicy);
public sealed record ScriptPhenomenaCapability(string Policy,string RecipientPolicy,string LifetimePolicy,long EffectDurationUs,
    int FuelTypeId,long FuelUnits,string CapacityPolicy);
public sealed record ScriptMutadaptiveCapability(string Policy,double BonusPerCycle,double MaximumBonus,long Generation,string? TargetId,
    long CompletedCycles,double Multiplier);
public sealed record ScriptReactiveArmorCapability(string Policy,DamageVector InitialResistances,DamageVector Resistances,
    double ShiftPerCycle,string DamageSampling,string StopPolicy);
public sealed record ScriptAbility(string Id,string Mechanism,ScriptSupport Support,string TargetPolicy,
    bool Active,string? TargetId,long Activations,long ReadyAtUs,long ReactivationReadyAtUs,
    ScriptNumber RangeMeters,ScriptNumber CycleUs,ScriptNumber CapacitorCostGJ,
    int Ammo,int AmmoPerActivation,ScriptAvailability Availability)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptMutadaptiveCapability? Mutadaptive {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptReactiveArmorCapability? ReactiveArmor {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptAutoTargetingCapability? AutoTargeting {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptDefenderCapability? Defender {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptBreacherCapability? BreacherPod {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptEmergencyHullCapability? BreachControl {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptBurstJammerCapability? BurstJammer {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptFighterEcmCapability? FighterEcm {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptEmergencyHullCapability? EmergencyHull {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptPhenomenaCapability? Phenomena {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptMicroJumpCapability? ShipMicroJump {get;init;}
    public ScriptCycleMode CycleMode {get;init;}=ScriptCycleModes.Missing(false);
    public ScriptAbilitySemantics Semantics { get; init; }=new(ScriptClassificationState.unknown,[],[],null,null,"NOT_PROJECTED");
    public ScriptAbilityOverload Overload { get; init; }=new(ScriptSupport.unknown,null,null,"NOT_PROJECTED");
    public ScriptAbilityReload Reload { get; init; }=new(ScriptSupport.unknown,"NOT_PROJECTED",null,null,null,null);
    public ScriptChargeConfiguration ChargeExchange {get;init;}=new(ScriptSupport.unknown,"NOT_PROJECTED",null,null,null,null,[]);
    public ScriptModuleScriptConfiguration ModuleScriptExchange {get;init;}=new(ScriptSupport.unknown,"NOT_PROJECTED",null,null,null,null,null,null,[]);
}
public sealed record ScriptEntity(string Id,string Team,string Kind,string SpatialPresence,bool Destroyed,
    Vec3 PositionMeters,Vec3 VelocityMetersPerSecond,ScriptNumber HitpointsHP,ScriptNumber CapacitorGJ,
    ScriptNumber MaximumSpeedMetersPerSecond,ScriptNumber LockRangeMeters,ScriptNumber SignatureRadiusMeters,
    IReadOnlyList<string> CompletedLocks,IReadOnlyDictionary<string,long> LockDeadlinesUs,
    IReadOnlyList<ScriptAbility> Abilities)
{
    public ScriptNumber BreacherReceivedMultiplier {get;init;}=new(ScriptValueState.unknown,null,"BREACHER_NATIVE_RECEIVER_UNAVAILABLE");
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public CapitalMicroJumpWarpRestriction? MicroJumpWarpRestriction {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptSharedFuel? SharedFuel {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptDrone? Drone {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptDroneBay? DroneBay {get;init;}
    public ScriptEntityControls? Controls {get;init;}
    public ScriptTransportDoomsday TransportDoomsday {get;init;}=ScriptTransportDoomsdayViews.Missing();
    public ScriptTransportWarpGate TransportWarpGate {get;init;}=ScriptTransportDoomsdayViews.UnknownGate();
    public ScriptNaniteRepairs NaniteRepairs {get;init;}=ScriptNaniteRepairViews.Missing();
    public ScriptPulsedDoomsday PulsedDoomsday {get;init;}=ScriptPulsedDoomsdayViews.Missing();
    public ScriptBeamDoomsday BeamDoomsday {get;init;}=ScriptBeamDoomsdayViews.Missing();
    public ScriptDoomsday Doomsday {get;init;}=ScriptDoomsdayViews.Missing();
    public IReadOnlyList<CollectionResourceHoldView> ResourceHolds {get;init;}=[];
    public IReadOnlyList<SalvageModuleView> SalvageModules {get;init;}=[];
    public IReadOnlyList<MiningModuleView> MiningModules {get;init;}=[];
    public ScriptCollector Collector {get;init;}=ScriptCollection.MissingCollector();
    public ScriptCollectionHold CollectionHold {get;init;}=ScriptCollection.MissingHold();
    public ScriptFighter Fighter {get;init;}=new(ScriptValueState.unknown,"NOT_PROJECTED",null,null,null,null,null);
    public ScriptFighterBay FighterBay {get;init;}=ScriptFighterBays.Missing(ScriptValueState.unknown,"NOT_PROJECTED");
    public ScriptSensorStrengths SensorStrengths {get;init;}=new(ScriptNumber.Read(null,"NOT_PROJECTED"),ScriptNumber.Read(null,"NOT_PROJECTED"),ScriptNumber.Read(null,"NOT_PROJECTED"),ScriptNumber.Read(null,"NOT_PROJECTED"));
    public ScriptCrystalInventory CrystalInventory {get;init;}=new(ScriptSupport.unknown,"NOT_PROJECTED",null,[],[],[]);
    public ScriptFacing Facing { get; init; }=new(ScriptValueState.unknown,null,null,"FACING_NOT_MODELED");
}
public sealed record ScriptContact(string Id,string Team,string Kind,bool Destroyed,Vec3 PositionMeters,
    Vec3 VelocityMetersPerSecond,ScriptNumber HitpointsHP,ScriptNumber SignatureRadiusMeters);
public sealed record ScriptFeatureState(ScriptSupport Support,string ReasonCode);
public sealed record ScriptFrame(string ContractId,int Revision,long TimeUs,long ObservedRevision,string Team,
    SensorPolicy Sensors,IReadOnlyList<ScriptEntity> OwnedEntities,IReadOnlyList<ScriptContact> Contacts,
    IReadOnlyList<MissileContact> Missiles,IReadOnlyList<BombContact> Bombs,
    ScriptFeatureState CommandFeedback,ScriptFeatureState AdvancedEquipmentViews)
{
    public IReadOnlyList<NativeBurstProjectorView> NativeBurstProjectors {get;init;}=[];
    public IReadOnlyList<BreacherView> BreacherAttachments {get;init;}=[];
    public IReadOnlyList<StasisProbeLauncherView> StasisProbeLaunchers {get;init;}=[];
    public IReadOnlyList<WarpProbeLauncherView> WarpProbeLaunchers {get;init;}=[];
    public IReadOnlyList<ProbeLauncherView> ProbeLaunchers {get;init;}=[];
    public HackingView Hacking {get;init;}=new(ScriptSupport.unsupported,null,[],[],0,[]);
    public IReadOnlyList<DirectionalScanView> DirectionalScans {get;init;}=[];
    public IReadOnlyList<MiningSurveyView> MiningSurveys {get;init;}=[];
    public IReadOnlyList<ScriptCollectionSite> CollectionSites {get;init;}=[];
    public ScriptCollectionTransferWindow CollectionTransfers {get;init;}=new(128,0,[]);
    public ScriptWarpView Warp {get;init;}=new(ScriptSupport.unsupported,"WARP_ENTRY_DISABLED",[],[],[]);
    public ScriptShipJumpWindow ShipMicroJumps { get; init; } = new(128,0,[]);
    public ScriptLifecycleWindow LifecycleFeedback { get; init; } = new(ScriptLifecycles.RetentionLimit,ScriptLifecycles.RetentionCharacters,1,0,[]);
    public ScriptExecutionWindow ExecutionFeedback { get; init; } = new(ScriptExecutions.RetentionLimit,ScriptExecutions.RetentionCharacters,1,0,[]);
    public ScriptFeedbackWindow Feedback { get; init; } = new(ScriptFeedback.RetentionLimit,ScriptFeedback.RetentionCharacters,1,0,[]);
}
// JS returns an actual JSON value for Memory, unlike the internal controller transport's JSON text.
public sealed record ScriptDecisionEnvelope(JsonElement Memory,IReadOnlyList<Intent> Intents);

/// <summary>Allowlisted projection of an already team-filtered observation; never reads the world or global events.</summary>
public static class ScriptFrames
{
    public const string ContractId="nengine-script-v2";
    public const int Revision=39;
    public static ScriptFrame Project(Observation observation)=>new(ContractId,Revision,observation.TimeUs,observation.Revision,observation.Team,
        observation.Sensors with{},observation.OwnedShips.Select(ship=>new ScriptEntity(ship.Id,ship.Team,ship.EntityKind,ship.SpatialPresence,
            ship.Destroyed,ship.Position with{},ship.Velocity with{},ScriptNumber.Known(ship.Hitpoints),ScriptNumber.Known(ship.Capacitor),
            ScriptNumber.Read(ship.Capabilities?.MaxSpeed,"CAPABILITIES_UNAVAILABLE"),
            ScriptNumber.Read(ship.Capabilities?.LockRange,"CAPABILITIES_UNAVAILABLE"),
            ScriptNumber.Read(ship.Capabilities?.SignatureRadiusMeters,"SIGNATURE_UNAVAILABLE"),
            ship.CompletedLocks.ToArray(),new Dictionary<string,long>(ship.Locks,StringComparer.Ordinal),
            ship.Abilities.Select(ability=>Describe(ship,ability,observation)).ToArray()){
                MicroJumpWarpRestriction=ship.Capabilities?.MicroJumpWarpRestriction,
                BreacherReceivedMultiplier=ScriptNumber.Read(ship.Capabilities?.NativeGraphTraces?.GetValueOrDefault("ship/6255")?.Value,"BREACHER_NATIVE_RECEIVER_UNAVAILABLE"),
                Controls=ScriptEntityControlViews.Describe(ship,observation),
                CrystalInventory=ScriptCrystals.Describe(ship.Id,observation),
                NaniteRepairs=ScriptNaniteRepairViews.Describe(ship.Id,observation),
                SharedFuel=ScriptSharedFuelViews.Describe(ship.Id,observation),
                TransportDoomsday=ScriptTransportDoomsdayViews.Describe(ship.Id,observation),TransportWarpGate=ScriptTransportDoomsdayViews.Gate(ship.Id,observation),
                Doomsday=ScriptDoomsdayViews.Describe(ship.Id,observation),BeamDoomsday=ScriptBeamDoomsdayViews.Describe(ship.Id,observation),PulsedDoomsday=ScriptPulsedDoomsdayViews.Describe(ship.Id,observation),
                ResourceHolds=observation.CollectionResourceHolds.Where(h=>h.OwnerId==ship.Id).Select(Wire.Clone).ToArray(),SalvageModules=observation.SalvageModules.Where(m=>m.EntityId==ship.Id).Select(Wire.Clone).ToArray(),MiningModules=observation.MiningModules.Where(m=>m.EntityId==ship.Id).Select(Wire.Clone).ToArray(),Collector=ScriptCollection.Describe(ship,observation),CollectionHold=ScriptCollection.Hold(ship.Id,observation),
                Drone=ScriptDrones.Describe(ship),DroneBay=ScriptDrones.Bay(ship,observation),
                Fighter=ScriptFighters.Describe(ship),
                FighterBay=ScriptFighterBays.Describe(ship,observation),
                SensorStrengths=ScriptFighters.Sensors(ship),
                Facing=ship.Facing is {} facing?new(ScriptValueState.known,facing.Direction with{},facing.RuleVersion,null):new(ScriptValueState.unknown,null,null,"FACING_NOT_MODELED")}).ToArray(),
        observation.Contacts.Select(contact=>new ScriptContact(contact.Id,contact.Team,contact.EntityKind,contact.Destroyed,
            contact.Position with{},contact.Velocity with{},ScriptNumber.Known(contact.Hitpoints),ScriptNumber.Read(null,"NOT_OBSERVED"))).ToArray(),
        observation.Missiles.Select(m=>m with{Position=m.Position with{}}).ToArray(),
        (observation.Bombs??[]).Select(b=>b with{Position=b.Position with{},Direction=b.Direction with{}}).ToArray(),
        new(ScriptSupport.supported,"TEAM_RECEIPTS_AND_ACTIVATION_ATTEMPTS"),
        new(ScriptSupport.unsupported,"USE_VERSION_BOUND_LEGACY_OBSERVATION")){
            Warp=ScriptWarp.Observe(observation),
            NativeBurstProjectors=observation.NativeBurstProjectors.Select(Wire.Clone).ToArray(),BreacherAttachments=observation.BreacherAttachments.Select(Wire.Clone).ToArray(),
            StasisProbeLaunchers=observation.StasisProbeLaunchers.Select(Wire.Clone).ToArray(),WarpProbeLaunchers=observation.WarpProbeLaunchers.Select(Wire.Clone).ToArray(),ProbeLaunchers=observation.ProbeLaunchers.Select(Wire.Clone).ToArray(),Hacking=Wire.Clone(observation.Hacking),DirectionalScans=observation.DirectionalScans.Select(Wire.Clone).ToArray(),MiningSurveys=observation.MiningSurveys.Select(Wire.Clone).ToArray(),CollectionSites=ScriptCollection.Sites(observation),CollectionTransfers=ScriptCollection.Transfers(observation),
            ShipMicroJumps=new(128,Math.Max(0,observation.ShipJumps.Count-128),observation.ShipJumps.OrderBy(j=>j.ActivationSequence).TakeLast(128).Select(j=>new ScriptShipJump(
                j.ActivationSequence,j.SourceId,j.AbilityId,j.Status,j.StartedAtUs,j.DueAtUs,j.EndedAtUs,j.EndSequence,j.CauseSequence,j.ReactivationReadyAtUs,j.Reason,j.BlockerEffectId,
                j.Before is null?null:j.Before with{},j.After is null?null:j.After with{},j.CompletionHeading is null?null:j.CompletionHeading with{},j.RetainedVelocity is null?null:j.RetainedVelocity with{}){GroupSettings=j.Settings.Group,GroupResult=j.GroupResult is null?null:Wire.Clone(j.GroupResult)}).ToArray()),
            Feedback=observation.Feedback with{Records=observation.Feedback.Records.ToArray()},
            LifecycleFeedback=observation.LifecycleFeedback with{Records=observation.LifecycleFeedback.Records.Select(ScriptLifecycles.CopyRecord).ToArray()},
            ExecutionFeedback=observation.ExecutionFeedback with{Records=observation.ExecutionFeedback.Records.ToArray()}};

    static ScriptAbility Describe(ShipState ship,AbilityState ability,Observation observation)
    {
        var effective=ship.Capabilities?.Abilities.GetValueOrDefault(ability.Id);
        // This is deliberately a partial negative check, never a substitute for ApplyIntent or the scheduler.
        var unavailable=ship.Destroyed?"ENTITY_DESTROYED":ModuleThermal.IsBurned(ship,ability.Id)?"MODULE_BURNED_OUT":
            effective?.EmergencyHullPolicy==NativeEmergencyHull.Policy&&ability.Activations!=0?"EMERGENCY_HULL_ALREADY_USED":
            effective?.BreachControlPolicy==NativeBreachControl.Policy&&ability.Activations!=0?"BREACH_CONTROL_ALREADY_USED":
            NativeDefender.Is(ability)&&ability.ReactivationReadyAtUs>observation.TimeUs?"DEFENDER_REACTIVATING":
            ability.Mechanism=="transportDoomsday"&&ability.ReadyAtUs>observation.TimeUs?"TRANSPORT_COOLDOWN":
            ability.Mechanism=="beamDoomsday"&&ability.ReadyAtUs>observation.TimeUs?"BEAM_COOLDOWN":
            ability.Mechanism=="burstProjector"&&ability.ReadyAtUs>observation.TimeUs?"BURST_PROJECTOR_COOLDOWN":
            ability.ShipJump is not null&&observation.CycleModes.Any(v=>v.EntityId==ship.Id&&v.Mode.CurrentCycle is not null&&v.Mode.MicroJumpRestriction.Support==ScriptSupport.supported)?"MODE_MICROJUMP_INHIBITED":
            ability.ShipJump is not null&&observation.ShipJumps.Any(j=>j.SourceId==ship.Id&&j.Status=="preparing")?"SHIP_MJD_PREPARING":
            ability.ShipJump is not null&&ability.ReactivationReadyAtUs>observation.TimeUs?"REACTIVATION_DELAY":null;
        return new(ability.Id,ability.Mechanism,Mechanisms.Registry.ContainsKey(ability.Mechanism)?ScriptSupport.supported:ScriptSupport.unknown,
            NativeDefender.Is(ability)?"automatic_visible_native_bomb":NativeAutoTargeting.Is(ability)?"automatic_prior_attacker":ability.Mechanism is "burstProjector" or "beamDoomsday" or "transportDoomsday"?"point":Mechanisms.SelfTargeted(ability)?"self":ability.Mechanism is "pulse" or "bomb"?"optional":"locked_entity",
            ability.Active,NativeDefender.Is(ability)||NativeAutoTargeting.Is(ability)||ability.Mechanism is "burstProjector" or "beamDoomsday" or "transportDoomsday"?null:ability.TargetId,ability.Activations,ability.ReadyAtUs,ability.ReactivationReadyAtUs,
            ScriptNumber.Read(effective?.Range,"ABILITY_CAPABILITIES_UNAVAILABLE"),
            ScriptNumber.Read(effective is null?null:effective.CycleUs,"ABILITY_CAPABILITIES_UNAVAILABLE"),
            ScriptNumber.Read(effective?.CapacitorCost,"ABILITY_CAPABILITIES_UNAVAILABLE"),ability.Ammo,ability.AmmoPerActivation,
            new(unavailable is null?ScriptAvailabilityState.unknown:ScriptAvailabilityState.blocked,unavailable??"COMMAND_AND_TARGET_VALIDATION_REQUIRED")){
                AutoTargeting=NativeAutoTargeting.Is(ability)?new(NativeAutoTargeting.Policy,
                    ScriptNumber.Read(ship.Capabilities?.NativeGraphTraces?.GetValueOrDefault("charge."+ability.Id+"/"+NativeAutoTargeting.RangeAttribute)?.Value,"AUTO_TARGETING_RANGE_UNAVAILABLE"),
                    "prior_boundary_paid_targeted_damage_enemy_ship_or_drone_not_ewar_fighter_or_area_only",
                    "nearest_visible_then_ordinal_identity_min_native_acquisition_flight_and_fitted_lock_range_no_lock_or_manual_target"):null,
                Defender=effective?.Defender is {} defender?new(NativeDefender.Policy,defender,ability.DefenderLaunches,
                    "prior_boundary_visible_in_flight_native_ship_bombs_including_same_team_within_30000m",
                    "nearest_then_ordinal_identity_no_lock_or_manual_target_empty_paid_scan_consumes_no_round",
                    "initial_aoe_then_surviving_arrivals_aggregate_native_layers_before_fuses_expiry_wins_contact_tie"):null,
                EmergencyHull=effective?.EmergencyHullPolicy==NativeEmergencyHull.Policy?new(NativeEmergencyHull.Policy,ability.Activations!=0,ability.Activations!=0&&!ModuleThermal.IsBurned(ship,ability.Id)?ability.ReadyAtUs:null,ModuleThermal.IsBurned(ship,ability.Id)):null,
                BreachControl=effective?.BreachControlPolicy==NativeBreachControl.Policy?new(NativeBreachControl.Policy,ability.Activations!=0,ability.Activations!=0&&!ModuleThermal.IsBurned(ship,ability.Id)?ability.ReadyAtUs:null,ModuleThermal.IsBurned(ship,ability.Id)):null,
                BreacherPod=effective?.Breacher is {} pod?new(NativeBreacherPod.Policy,pod,BreacherDamage.RuleVersion,"manual_single_paid_launch_no_auto_repeat"):null,
                Phenomena=effective?.Phenomena is {} phenomenon?new(NativePhenomena.Policy,NativePhenomena.RecipientPolicy,NativePhenomena.LifetimePolicy,
                    phenomenon.DurationUs,phenomenon.FuelTypeId,phenomenon.FuelUnits,DefenseCapacitySystem.Policy):null,
                Mutadaptive=ability.MutadaptiveRepair is {} mutadaptive&&ability.MutadaptiveProgress is {} progress
                    ?new(NativeMutadaptiveRepair.Policy,mutadaptive.BonusPerCycle,mutadaptive.MaximumBonus,progress.Generation,progress.TargetId,
                        progress.CompletedCycles,NativeMutadaptiveRepair.Multiplier(mutadaptive,progress.CompletedCycles)):null,
                ReactiveArmor=ability.ReactiveArmor is {} reactive&&ability.ReactiveArmorProgress is {} reactiveProgress
                    ?new(NativeReactiveArmor.Policy,reactive.InitialResistances,reactiveProgress.Resistances,reactive.ShiftPerCyclePercent,
                        "applied_armor_layer_only_half_open_paid_cycle","paid_boundary_stop_restart_before_due_resumes_chain"):null,
                BurstJammer=effective?.BurstJammer is {} jammer?new(NativeBurstJammer.Policy,jammer.Strengths,"other_uncloaked_in_space_ships_including_same_team_not_drones_or_fighters","paid_sample_resolved_after_same_boundary_shots_before_new_effects_instant_lockbreak_relocking_allowed"):null,
                FighterEcm=effective?.FighterEcmPolicy==NativeFighterEcm.Policy&&ship.Fighter is {} fighter&&effective.NativeEffects?.Single().Ecm is {} ecm
                    ?new(NativeFighterEcm.Policy,ScriptNumber.Read(NativeFighterEcm.SourceCostGJ,NativeFighterEcm.SourceCostReason),ScriptNumber.Known(NativeFighterEcm.ExperimentalCostGJ),
                        ability.Effects.Single().Ecm!.Strengths,ecm.Strengths,fighter.LivingMembers,ecm.FalloffMeters,"linear_living_members_experiment","single_squadron_roll_per_paid_cycle_experiment"):null,
                ShipMicroJump=ability.ShipJump is {} jump?new(jump.Group?.Policy??ShipMicroJump.RuleVersion,jump.DistanceMeters,jump.PreparationUs,jump.ReactivationDelayUs,
                    jump.Group is null?null:jump.Group with{},GroupMicroJump.CarriesScannerProbes(jump.Group?.Policy)?ScriptSupport.supported:ScriptSupport.unsupported,
                    GroupMicroJump.CarriesWarpProbes(jump.Group?.Policy)?ScriptSupport.supported:ScriptSupport.unsupported,
                    GroupMicroJump.CarriesStasisProbes(jump.Group?.Policy)?ScriptSupport.supported:ScriptSupport.unsupported):null,
                CycleMode=ScriptCycleModes.Describe(ship,ability,observation),
                Semantics=ScriptAbilityDescriptions.Describe(ability),Overload=ScriptAbilityDescriptions.Overload(ship,ability),ChargeExchange=ScriptCharges.Describe(ship,ability,observation),ModuleScriptExchange=ScriptModuleScripts.Describe(ship,ability,observation),
                Reload=ScriptReloads.Describe(ship,ability)};
    }
}
