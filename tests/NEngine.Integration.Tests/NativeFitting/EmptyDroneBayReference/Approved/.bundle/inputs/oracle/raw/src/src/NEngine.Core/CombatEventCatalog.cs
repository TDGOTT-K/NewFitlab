namespace NEngine.Core;

public sealed record EventAmountDescriptor(ScriptValueState State,string? Metric,string? Unit,string? ReasonCode);
public sealed record CombatEventDescription(string Kind,string PayloadSchema,string Visibility,EventAmountDescriptor Amount,
    IReadOnlyList<string> PossibleStableScriptStreams,EventIdentityFields Identities);
public sealed record CombatEventCatalogDocument(string Id,int Revision,string EngineVersion,string Scope,string Compatibility,
    string IdentityPolicy,string TimeUnit,string AmountPolicy,string PayloadPolicy,IReadOnlyList<CombatEventDescription> Events);

public static class CombatEventCatalog
{
    public const string Id="nengine-combat-events-v1";
    public const int Revision=34;
    public static string Name(CombatEventKind kind)=>Enum.IsDefined(kind)?kind.ToString():throw new EngineException("UNKNOWN_EVENT_KIND","Engine emission requires a registered event kind.");
    public static CombatEventCatalogDocument Describe()=>new(Id,Revision,Simulation.EngineVersion,"engine_generated_raw_events_not_complete_game_mechanism_coverage",
        "case_sensitive_names_new_kinds_are_additive_consumers_preserve_unknown_kinds","sequence_is_run_scoped_global_order_identity_roles_are_possible_domains_not_presence_or_resolution_never_infer_domain_from_value",
        "us","descriptor_state_classifies_meaning_not_runtime_value_null_is_not_zero_known_units_do_not_guarantee_nonnull_amount",
        "CombatEvent_is_shared_schema_no_narrowed_per_kind_union_claim_possible_streams_require_owning_team_visibility_and_projection_conditions",
        Array.AsReadOnly(Enum.GetValues<CombatEventKind>().Select(kind=>new CombatEventDescription(Name(kind),"CombatEvent","operator_all_teams_not_team_script_observation",
            Amount(kind),Streams(kind),CombatEventIdentities.Describe(kind))).OrderBy(e=>e.Kind,StringComparer.Ordinal).ToArray()));
    static EventAmountDescriptor Amount(CombatEventKind kind)=>kind switch{
        CombatEventKind.ReactiveArmorCycleStarted or CombatEventKind.ReactiveArmorCycleEnded=>new(ScriptValueState.notApplicable,null,null,"REACTIVE_ARMOR_PAID_CYCLE_IN_TYPED_PAYLOAD"),
        CombatEventKind.DefenderScanned=>new(ScriptValueState.known,"consumedRounds","rounds",null),
        CombatEventKind.DefenderLaunched=>new(ScriptValueState.known,"nominalDamage","HP",null),
        CombatEventKind.DefenderImpactResolved=>new(ScriptValueState.known,"attributedAppliedHitpointLoss","HP",null),
        CombatEventKind.DefenderEnded=>new(ScriptValueState.notApplicable,null,null,"PROJECTILE_END_REASON_WITH_ORIGINAL_PAID_SCAN_ORIGIN"),
        CombatEventKind.BreacherPodLaunched or CombatEventKind.BreacherAttached or CombatEventKind.BreacherEnded or CombatEventKind.SpatialTripInterrupted=>new(ScriptValueState.notApplicable,null,null,"DEDICATED_LIFECYCLE_IN_TYPED_PAYLOAD"),
        CombatEventKind.BreacherTickResolved=>new(ScriptValueState.known,"appliedHitpointLoss","HP",null),
        CombatEventKind.PhenomenaEmitted=>new(ScriptValueState.notApplicable,null,null,"PAID_PHENOMENA_EMISSION_NOT_RECIPIENT_COUNT_OR_COMPLETED_EFFECT"),
        CombatEventKind.HackingStarted=>new(ScriptValueState.known,"paidCapacitor","GJ",null),
        CombatEventKind.HackingAdvanced or CombatEventKind.HackingEnded=>new(ScriptValueState.notApplicable,null,null,"HACKING_TURN_AND_LIFECYCLE_IN_TYPED_PAYLOAD"),
        CombatEventKind.StasisProbeDamaged=>new(ScriptValueState.known,"appliedHitpointLoss","HP",null),
        CombatEventKind.StasisProbeDamageAttributed=>new(ScriptValueState.known,"attributedAppliedHitpointLoss","HP",null),
        CombatEventKind.StasisProbeLaunched or CombatEventKind.StasisProbeDetonated or CombatEventKind.StasisProbeDestroyed=>new(ScriptValueState.notApplicable,null,null,"STASIS_PROBE_LIFECYCLE_IN_TYPED_PAYLOAD"),
        CombatEventKind.InterdictionProbeLaunched or CombatEventKind.InterdictionProbeExpired or CombatEventKind.InterdictionProbeDestroyed=>new(ScriptValueState.notApplicable,null,null,"WARP_PROBE_LIFECYCLE_IN_TYPED_PAYLOAD"),
        CombatEventKind.InterdictionProbeDamaged=>new(ScriptValueState.known,"appliedHitpointLoss","HP",null),
        CombatEventKind.InterdictionProbeDamageAttributed=>new(ScriptValueState.known,"attributedAppliedHitpointLoss","HP",null),
        CombatEventKind.ProbeLaunched or CombatEventKind.ProbeReturned or CombatEventKind.ProbeUnresolved=>new(ScriptValueState.notApplicable,null,null,"PROBE_LIFECYCLE_IN_TYPED_PAYLOAD"),
        CombatEventKind.DirectionalScanCompleted=>new(ScriptValueState.notApplicable,null,null,"SCAN_CONTACTS_IN_TYPED_PAYLOAD"),
        CombatEventKind.MiningSurveyStarted or CombatEventKind.MiningSurveySampled or CombatEventKind.MiningSurveyEnded=>new(ScriptValueState.notApplicable,null,null,"SURVEY_VALUES_IN_TYPED_PAYLOAD"),
        CombatEventKind.TransportDoomsdayStarted or CombatEventKind.TransportDoomsdayEnergyWave or CombatEventKind.TransportDoomsdayEnded=>new(ScriptValueState.notApplicable,null,null,"TRANSPORT_VALUES_IN_TYPED_PAYLOAD"),
        CombatEventKind.BeamDoomsdayStarted or CombatEventKind.BeamDoomsdayEnergyWave or CombatEventKind.BeamDoomsdayPulse or CombatEventKind.BeamDoomsdayEnded=>new(ScriptValueState.notApplicable,null,null,"BEAM_VALUES_IN_TYPED_PAYLOAD"),
        CombatEventKind.DoomsdayStarted or CombatEventKind.DoomsdayDelivered or CombatEventKind.DoomsdayCancelled=>new(ScriptValueState.notApplicable,null,null,"DOOMSDAY_VALUES_IN_PAYLOAD"),
        CombatEventKind.NaniteRepairStarted or CombatEventKind.NaniteRepairCompleted or CombatEventKind.NaniteRepairCancelled=>new(ScriptValueState.notApplicable,null,null,"NANITE_REPAIR_VALUES_IN_PAYLOAD"),
        CombatEventKind.CollectionCargoTransferred or CombatEventKind.CollectionStarted or CombatEventKind.CollectionCompleted or CombatEventKind.CollectionRenewalResolved or CombatEventKind.CollectionCancelled=>new(ScriptValueState.notApplicable,null,null,"COLLECTION_UNITS_IN_PAYLOAD"),
        CombatEventKind.DefenseCapacityChanged=>new(ScriptValueState.notApplicable,null,null,"LAYER_VALUES_IN_PAYLOAD"),
        CombatEventKind.CycleModeStarted or CombatEventKind.CycleModeEnded or CombatEventKind.BastionCycleStarted or CombatEventKind.BastionCycleEnded=>new(ScriptValueState.notApplicable,null,null,"NO_RAW_AMOUNT"),
        CombatEventKind.Activated or CombatEventKind.WarpPaid=>new(ScriptValueState.known,"spentCapacitor","GJ",null),
        CombatEventKind.ReloadStarted=>new(ScriptValueState.known,"reservedRounds","rounds",null),
        CombatEventKind.ReloadCompleted=>new(ScriptValueState.known,"loadedRounds","rounds",null),
        CombatEventKind.ReloadCancelled=>new(ScriptValueState.known,"returnedRounds","rounds",null),
        CombatEventKind.LockTimingChanged=>new(ScriptValueState.known,"sampledLockDuration","s",null),
        CombatEventKind.ShipJumpCompleted=>new(ScriptValueState.known,"displacement","m",null),
        CombatEventKind.AmmunitionConsumed=>new(ScriptValueState.known,"consumedRounds","rounds",null),
        CombatEventKind.AreaPulse=>new(ScriptValueState.known,"pulseRadius","m",null),
        CombatEventKind.BombApplicationResolved or CombatEventKind.TurretResolved or CombatEventKind.FighterTurretResolved or CombatEventKind.MissileApplicationResolved or CombatEventKind.MissileImpacted=>new(ScriptValueState.known,"damageBeforeLayers","HP",null),
        CombatEventKind.BombDamaged or CombatEventKind.FighterDamageResolved or CombatEventKind.LayeredDamageResolved or CombatEventKind.HitpointsChanged=>new(ScriptValueState.known,"appliedHitpointLoss","HP",null),
        CombatEventKind.BombLaunched or CombatEventKind.BombDetonated or CombatEventKind.MissileLaunched or CombatEventKind.WeaponSampled=>new(ScriptValueState.known,"nominalDamage","HP",null),
        CombatEventKind.BombLockbreakResolved=>new(ScriptValueState.known,"lockbreakProbability","probability",null),
        CombatEventKind.BurstJammerResolved=>new(ScriptValueState.known,"clearedLocks","count",null),
        CombatEventKind.BurstProjectorStarted or CombatEventKind.BurstProjectorResolved or CombatEventKind.BurstProjectorEnded=>new(ScriptValueState.notApplicable,null,null,"BURST_PROJECTOR_VALUES_IN_TYPED_PAYLOAD"),
        CombatEventKind.ChargeChangeStarted or CombatEventKind.ChargeChangeCompleted or CombatEventKind.ChargeChangeCancelled=>new(ScriptValueState.known,"reservedDestinationRounds","rounds",null),
        CombatEventKind.CrystalDestroyed or CombatEventKind.CrystalWearSampled=>new(ScriptValueState.known,"crystalWearIncrement","HP",null),
        CombatEventKind.DamageAdjusted=>new(ScriptValueState.known,"aggregateDamageAfterModeBeforeLayers","HP",null),
        CombatEventKind.DamageBlocked=>new(ScriptValueState.known,"blockedDamageRequest","HP",null),
        CombatEventKind.DamageRequested=>new(ScriptValueState.known,"damageRequestBeforeModeAndLayers","HP",null),
        CombatEventKind.ProjectileDamaged=>new(ScriptValueState.known,"projectileDamageRequestBeforeClamp","HP",null),
        CombatEventKind.DetachedEnergyResolved or CombatEventKind.EnergyResolved=>new(ScriptValueState.known,"appliedEnergy","GJ",null),
        CombatEventKind.FighterAttackResolved=>new(ScriptValueState.known,"damageBeforeLayers","HP",null),
        CombatEventKind.VortonResolved=>new(ScriptValueState.known,"totalChainDamageBeforeLayers","HP",null),
        CombatEventKind.ModuleThermalDamage=>new(ScriptValueState.known,"appliedModuleHitpointLoss","HP",null),
        CombatEventKind.NavigationSampled=>new(ScriptValueState.known,"sampledTargetDistance","m",null),
        CombatEventKind.RepairApplied or CombatEventKind.RepairCancelled=>new(ScriptValueState.known,"appliedRepair","HP",null),
        CombatEventKind.RepairScheduled=>new(ScriptValueState.known,"activationSampledRepair","HP",null),
        CombatEventKind.ScriptChangeStarted or CombatEventKind.ScriptChangeCompleted or CombatEventKind.ScriptChangeCancelled=>new(ScriptValueState.known,"requestedDestinationScriptPresent","boolean01",null),
        CombatEventKind.SpoolReset=>new(ScriptValueState.known,"priorSpoolMultiplier","multiplier",null),
        CombatEventKind.ActivationFailed or CombatEventKind.BombDestroyed or CombatEventKind.Cloaked or CombatEventKind.CommandAccepted or
        CombatEventKind.CommandRejected or CombatEventKind.CommandRepeated or CombatEventKind.ControllerFault or CombatEventKind.CrystalChangeCancelled or
        CombatEventKind.CrystalChangeCompleted or CombatEventKind.CrystalChangeStarted or CombatEventKind.Decloaked or CombatEventKind.DroneStateChanged or
        CombatEventKind.EffectAttempted or CombatEventKind.EffectEnded or CombatEventKind.EntropicStopped or CombatEventKind.FighterAbilitySampled or
        CombatEventKind.FighterAbilityStopped or CombatEventKind.FighterJumpCancelled or CombatEventKind.FighterJumpCompleted or CombatEventKind.FighterJumpFailed or
        CombatEventKind.FighterJumpPreparing or CombatEventKind.FighterServiceCancelled or CombatEventKind.FighterServiceCompleted or CombatEventKind.FighterServiceStarted or
        CombatEventKind.FighterShieldParametersChanged or CombatEventKind.FighterStateChanged or CombatEventKind.InterdictionFieldExpired or CombatEventKind.InterdictionFieldStarted or
        CombatEventKind.JumpCloakEnded or CombatEventKind.LockCompleted or CombatEventKind.LockLost or CombatEventKind.LockStarted or
        CombatEventKind.MissileExpired or CombatEventKind.MissileTargetLost or CombatEventKind.ModeChanged or CombatEventKind.ModuleBurnedOut or
        CombatEventKind.MotionAnchored or CombatEventKind.NavigationEnded or CombatEventKind.NavigationStarted or CombatEventKind.ObservatoryActivated or
        CombatEventKind.ObservatoryDeployed or CombatEventKind.ObservatoryDestroyed or CombatEventKind.ObservatoryExpired or CombatEventKind.ObservatoryPulse or
        CombatEventKind.ProjectileDestroyed or CombatEventKind.ShipDestroyed or CombatEventKind.ShipJumpCancelled or CombatEventKind.ShipJumpFailed or
        CombatEventKind.ShipJumpPreparing or CombatEventKind.SpatialArrival or CombatEventKind.SpatialDeparture or CombatEventKind.SpatialTripCancelled or
        CombatEventKind.WarpEntryReady or CombatEventKind.WarpPaymentRejected or CombatEventKind.WarpRequestCancelled or CombatEventKind.WarpRequestFailed or
        CombatEventKind.WarpRequested or CombatEventKind.WeaponHeatCycleCancelled or CombatEventKind.WeaponHeatCycleCompleted or CombatEventKind.WeaponHeatCycleStarted or
        CombatEventKind.WeaponOverloadRequested=>new(ScriptValueState.notApplicable,null,null,"NO_RAW_AMOUNT"),
        CombatEventKind.EffectStarted=>new(ScriptValueState.unknown,null,null,"EFFECT_CHANNEL_SEMANTICS_REQUIRED"),
        CombatEventKind.RechargeTimingChanged=>new(ScriptValueState.unknown,null,null,"RESOURCE_PAYLOAD_UNIT_REQUIRED"),
        _=>new(ScriptValueState.unknown,null,null,"RAW_AMOUNT_SEMANTICS_NOT_REGISTERED")};
    static IReadOnlyList<string> Streams(CombatEventKind kind){
        var result=new List<string>();var name=Name(kind);
        if(kind is CombatEventKind.CommandAccepted or CombatEventKind.CommandRejected or CombatEventKind.CommandRepeated or CombatEventKind.Activated or CombatEventKind.ActivationFailed)result.Add("feedback");
        if(ScriptExecutions.Events.Any(e=>e.EventKind==name))result.Add("executionFeedback");
        if(kind is CombatEventKind.LockStarted or CombatEventKind.LockCompleted or CombatEventKind.LockLost
            or CombatEventKind.ReloadStarted or CombatEventKind.ReloadCompleted or CombatEventKind.ReloadCancelled
            or CombatEventKind.ChargeChangeStarted or CombatEventKind.ChargeChangeCompleted or CombatEventKind.ChargeChangeCancelled
            or CombatEventKind.ScriptChangeStarted or CombatEventKind.ScriptChangeCompleted or CombatEventKind.ScriptChangeCancelled
            or CombatEventKind.CrystalChangeStarted or CombatEventKind.CrystalChangeCompleted or CombatEventKind.CrystalChangeCancelled
            or CombatEventKind.WarpRequested or CombatEventKind.WarpRequestCancelled or CombatEventKind.WarpRequestFailed or CombatEventKind.WarpEntryReady
            or CombatEventKind.WarpPaid or CombatEventKind.WarpPaymentRejected or CombatEventKind.SpatialDeparture or CombatEventKind.SpatialArrival or CombatEventKind.SpatialTripCancelled or CombatEventKind.SpatialTripInterrupted)result.Add("lifecycleFeedback");
        return result.AsReadOnly();
    }
}
