using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveBattleParticipant
{
    public string? AncillaryRepairPolicy { get; init; }
    public string? MutadaptiveRepairPolicy { get; init; }
    public string? ReactiveArmorPolicy { get; init; }
    public StasisProbeExperiment? StasisProbeExperiment {get;init;}
    public WarpProbeExperiment? WarpProbeExperiment {get;init;}
    public ProbeExperiment? ProbeExperiment {get;init;}
    public BattleFuelExperiment? SharedFuelExperiment {get;init;}
    public TransportDoomsdayExperiment? TransportDoomsdayExperiment {get;init;}
    public BeamDoomsdayExperiment? BeamDoomsdayExperiment {get;init;}
    public DoomsdayExperiment? DoomsdayExperiment {get;init;}
    public NaniteRepairExperiment? NaniteRepairExperiment {get;init;}
    public CollectionStorageExperiment? CollectionStorageExperiment {get;init;}
    public string? HackingExperiment {get;init;}
    public string? SalvageModuleExperiment {get;init;}
    public string? MiningModuleExperiment {get;init;}
    public string? CollectionDeliveryPolicy {get;init;}
    public Dictionary<int,long> CycleModeFuel { get; init; } = [];
    public Dictionary<string,EveCycleModeExperiment> CycleModeExperiments { get; init; } = [];
    public string? CommandBurstExperiment { get; init; }
    public string? BurstJammerPolicy { get; init; }
    public string? EmergencyHullPolicy { get; init; }
    public string? BreacherPodPolicy { get; init; }
    public NativeDefenderExperiment? DefenderExperiment { get; init; }
    public string? AutoTargetingPolicy { get; init; }
    public string? BreachControlPolicy { get; init; }
    public string? PhenomenaPolicy { get; init; }
    public string? BurstProjectorPolicy { get; init; }
    public NativeShipMicroJumpExperiment? ShipMicroJumpExperiment { get; init; }
    public string? CapacitorInjectionPolicy { get; init; }
    public string? CloakingPolicy { get; init; }
    public JumpArrival? JumpArrival { get; init; }
    public EveCrystalExchangeExperiment? CrystalExchangeExperiment { get; init; }
    public EveCrystalExperiment? CrystalExperiment { get; init; }
    public EveCrystalExperiment? MiningCrystalExperiment {get;init;}
    public string? TacticalModePolicy { get; init; }
    public string? EntropicPolicy { get; init; }
    public string? SmartbombPolicy { get; init; }
    public string? VortonPolicy { get; init; }
    public string? BombPolicy { get; init; }
    public NativeFighterExperiment? FighterExperiment { get; init; }
    public Dictionary<string,NativeFighterExperiment> FighterExperiments { get; init; } = [];
    public NativeDroneExperiment? DroneExperiment { get; init; }
    public required string Id { get; init; }
    public required string Team { get; init; }
    public required EveFitRequest Fit { get; init; }
    public required Vec3 Position { get; init; }
    public required Vec3 Velocity { get; init; }
    public required double? LockDurationSeconds { get; init; }
    public string? TargetingPolicy { get; init; }
    public required double ShieldFraction { get; init; }
    public required double ArmorFraction { get; init; }
    public required double HullFraction { get; init; }
    public required double CapacitorFraction { get; init; }
    public required Dictionary<string,EveWeaponSupply> Supplies { get; init; }
    public Dictionary<int,int>? AmmunitionCargo { get; init; }
    public Dictionary<string,List<int>> ChargeOptions { get; init; } = [];
    public Dictionary<string,List<int>> ScriptOptions { get; init; } = [];
    public Dictionary<string,string> HicModeExchangeExperiments { get; init; } = [];
    public List<string> WeaponOverloadExperiment { get; init; } = [];
    public ThermalDamagePlan? WeaponThermalDamageExperiment { get; init; }
    public List<string> ModuleOverloadExperiment { get; init; } = [];
    public Dictionary<string,string> FocusedInterdictionExperiments { get; init; } = [];
    public Dictionary<string,string> InterdictionEmitterExperiments { get; init; } = [];
    public Dictionary<string,string> NullifierCooldownExperiments { get; init; } = [];
    public Dictionary<string,string> StabilizerCooldownExperiments { get; init; } = [];
    public ThermalDamagePlan? ModuleThermalDamageExperiment { get; init; }
}
public sealed record EveBattleRequest
{
    public string? DirectionalScanPolicy {get;init;}
    public HackingEnvironment? Hacking {get;init;}
    public string? MiningSurveyPolicy {get;init;}
    public CollectionEnvironmentRequest? Collection {get;init;}
    public RemoteRepairEnvironment? RemoteRepairEnvironment { get; init; }
    public ObservatoryExperiment? Observatories { get; init; }
    public List<InterdictionFieldPlan> InterdictionFields { get; init; } = [];
    public WarpEntryPolicy? WarpEntry { get; init; }
    public string? CarriedEntityWarpPolicy { get; init; }
    public List<SpatialTrip> SpatialTrips { get; init; } = [];
    public SensorPolicy Sensors { get; init; } = new();
    public int SchemaVersion { get; init; } = 1;
    public required string Id { get; init; }
    public required ulong Seed { get; init; }
    public required int HorizonSeconds { get; init; }
    public required List<EveBattleParticipant> Participants { get; init; }
}
public sealed record EveBattleParticipantBinding(string ShipId,string InputFitHash,EveFitAnalysis ActiveFit,EveWeaponBatteryInput? Battery)
{
    public Dictionary<string,EveShipMicroJumpInput> ShipJumps { get; init; } = [];
    public Dictionary<string,EvePropulsionInput> Propulsion { get; init; } = [];
    public Dictionary<string,EveHardenerInput> Hardeners { get; init; } = [];
    public Dictionary<string,EveLocalSensorBoostInput> LocalSensors { get; init; } = [];
    public EveAmmoCargoInput? AmmoCargo { get; init; }
    public Dictionary<string,EveDefenderInput> Defenders { get; init; } = [];
}
public sealed record EveBattleAssembly(EveDataBinding Source,EveBattleRequest Request,Scenario Scenario,List<EveBattleParticipantBinding> Participants)
{
    public string RuleVersion { get; init; } = EveBattleAssembler.RuleVersion;
    public bool FullCombatSupported=>false;
    public string Scope=>"registered_cold_charge_and_script_variants_with_weapon_batteries_defense_recharge_and_motion_synthetic_battle";
    public string TargetedEwarPolicy=>RangedEffects.RuleVersion;
    public string Limitations=>"Official inputs with experimental lock progress, geometry and cycle ordering. Native conventional combat drones require scripted-two-speed-live-carrier-v2: initially in bay, explicit acquisition/docking parameters and registered carrier heat/burnout/charge/script graphs. Live drone damage, motion, shield/capacitor and control distance follow the carrier graph; changes to armor/hull capacity, damage type, bay volume, bandwidth, count or receiver admission remain rejected. Drone inertia, speed switching and script-controlled target acquisition are declared experiments, not server AI certification. Native fighters require an explicit fixed-input experiment: primary-only v1, MWD v2, or the explicit rocket v3 experiment, with declared cooldown and service policies. Heavy fighter rockets require the explicit v3 instant-application, squadron-charge, finite docked rearm experiment; no native fighter rocket projectile/interception model is certified. Member passive recharge remains unsupported. Carrier changes to fighter inputs are refused. No external cargo transfers, unsupported active modules, timed boosters or complete dynamic fitting graph.";
}

public static class EveBattleAssembler
{
    static EngineException FitNotReady(EveBattleRequest request,EveBattleParticipant participant,EveFitAnalysis analysis,string message){
        var path="/participants/"+request.Participants.IndexOf(participant)+"/fit";
        var issues=analysis.Errors.Concat(analysis.Warnings.Where(w=>w.Code=="RESOURCE_EXCEEDED")).Select(issue=>issue with{
            Details=issue.Details is {} details?details with{FieldPath=details.FieldPath is null?path:path+details.FieldPath}:new(FieldPath:path,InstanceId:issue.InstanceId)}).ToArray();
        return new EngineException("EVE_BATTLE_FIT_NOT_READY",message,new(FieldPath:path,TypeId:participant.Fit.ShipTypeId,InstanceId:participant.Id)){Issues=issues};
    }
    public const string RuleVersion="eve-battle-assembly-v160";
    public static EveBattleAssembly Create(SdeStore store,EveBattleRequest input)
    {
        if(input is null||input.SchemaVersion!=1||input.HorizonSeconds is <1 or >3600||input.Participants is null||input.Participants.Count<1||input.Participants.Count>CapitalMicroJump.ParticipantLimit(input)
            ||input.Participants.Any(p=>p is null)||input.Participants.Select(p=>p.Id).Distinct().Count()!=input.Participants.Count)
            throw new EngineException("EVE_BATTLE_INPUT","Version 1, 1..32 unique ships (1..128 with explicit native capital-field policy) and a 1..3600 second horizon required.");
        FittingCompiler.CheckId(input.Id);
        SensorSystem.Validate(input.Sensors);
        foreach(var p in input.Participants){
            if(new[]{p.ShieldFraction,p.ArmorFraction,p.HullFraction,p.CapacitorFraction}.Any(f=>!double.IsFinite(f)||f<0||f>1)||p.HullFraction==0
                ||(p.TargetingPolicy is null?p.LockDurationSeconds is not double seconds||!double.IsFinite(seconds)||seconds is <.001 or >3600:p.TargetingPolicy!=TargetLocking.FormulaVersion||p.LockDurationSeconds is not null)
                ||p.Position is null||p.Velocity is null||p.Supplies is null||p.Fit is null)
                throw new EngineException("EVE_BATTLE_INITIAL_STATE","Explicit finite fractions, living hull, positions, velocity and supplies required; choose a bounded lock duration or an admitted target-dependent policy.");
            WorldFactory.CheckVector(p.Position);WorldFactory.CheckVector(p.Velocity);
            if(p.MiningCrystalExperiment is not null&&p.MiningModuleExperiment is null)throw new EngineException("MINING_CRYSTAL_POLICY","Physical mining crystals require a mining module experiment.");
            EveBattleInventoryBinding.Validate(store,p);
        }
        var request=Wire.Clone(input);
        var scenario=new Scenario{CarriedEntityWarpPolicy=request.CarriedEntityWarpPolicy,HackingEnvironment=request.Hacking is null?null:Wire.Clone(request.Hacking),DirectionalScanPolicy=request.DirectionalScanPolicy,MiningSurveyPolicy=request.MiningSurveyPolicy,CollectionEnvironment=request.Collection is null?null:EveCollectionEnvironment.Compile(store,request.Collection,request.Participants.Select(p=>p.Id)),RemoteRepairEnvironment=request.RemoteRepairEnvironment is {} repairEnvironment?repairEnvironment with{}:null,InterdictionFields=Wire.Clone(request.InterdictionFields),WarpEntry=request.WarpEntry is null?null:Wire.Clone(request.WarpEntry),Id=request.Id,Seed=request.Seed,TimeLimitUs=request.HorizonSeconds*1_000_000L,Sensors=request.Sensors with{},SpatialTrips=Wire.Clone(request.SpatialTrips),Attributes=new(){Id=request.Id}};
        var bindings=new List<EveBattleParticipantBinding>();
        var activeFits=new Dictionary<string,EveFitRequest>(StringComparer.Ordinal);
        foreach(var participant in request.Participants.OrderBy(p=>p.Id,StringComparer.Ordinal)){
            FittingCompiler.CheckId(participant.Id);FittingCompiler.CheckId(participant.Team);
            var fractions=new[]{participant.ShieldFraction,participant.ArmorFraction,participant.HullFraction,participant.CapacitorFraction};
            var fit=participant.Fit;
            var breacherItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==4807).ToArray();
            if(breacherItems.Length==0?participant.BreacherPodPolicy is not null:participant.BreacherPodPolicy!=NativeBreacherPod.Policy)
                throw new EngineException("BREACHER_RUNTIME_POLICY","Native pods require the explicit HP-only settlement experiment.");
            if(breacherItems.Any(i=>i.Active||i.Overheated||i.ChargeTypeId is null||i.Mutation is not null||participant.ChargeOptions.ContainsKey(i.Id)||participant.ScriptOptions.ContainsKey(i.Id)||participant.ModuleOverloadExperiment.Contains(i.Id)||participant.WeaponOverloadExperiment.Contains(i.Id)))
                throw new EngineException("BREACHER_FIXED_SOURCE","Inactive cold fixed native pod sources required; no initial activation, heat or charge exchange.");
            var defenderItems=fit.Items.Where(i=>i.Online&&i.TypeId==EveDefenderStock.LauncherTypeId).ToArray();
            if(defenderItems.Length==0?participant.DefenderExperiment is not null:
                participant.DefenderExperiment is not {Policy:NativeDefender.Policy,SecurityClass:"nullsec",InsideForcefield:false})
                throw new EngineException("DEFENDER_RUNTIME_POLICY","Native Defender requires its exact explicit nullsec outside-forcefield experiment, with no unrelated policy.");
            if(defenderItems.Any(i=>i.Active||i.Overheated||i.ChargeTypeId is null||i.Mutation is not null
                ||participant.ChargeOptions.ContainsKey(i.Id)||participant.ScriptOptions.ContainsKey(i.Id)
                ||participant.ModuleOverloadExperiment.Contains(i.Id)||participant.WeaponOverloadExperiment.Contains(i.Id)))
                throw new EngineException("DEFENDER_FIXED_SOURCE","Inactive cold fixed native Defender sources required; no initial activation, heat or charge exchange.");
            if(defenderItems.Length!=0&&participant.AmmunitionCargo is null)
                throw new EngineException("DEFENDER_SUPPLIES","Native Defender requires an explicit shared ammunition cargo pool, including an empty pool.");
            // Validate the caller's actual state before activeFit normalizes activation flags.
            _=EveCycleModeAdmission.Compile(store,fit,participant.CycleModeExperiments,participant.DroneExperiment?.DefenseCapacityPolicy,
                fit.Fighters.Count==0?null:EveFighterBattle.ResolvePolicies(fit,participant.FighterExperiment,participant.FighterExperiments));
            var breachControlItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Array(store.Read("typeDogma",i.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==EveBreachControl.EffectId)).ToArray();
            if(breachControlItems.Length==0?participant.BreachControlPolicy is not null:participant.BreachControlPolicy!=NativeBreachControl.Policy)
                throw new EngineException("NATIVE_BREACH_CONTROL_POLICY","Explicit native single-use protection experiment required.");
            if(breachControlItems.Any(i=>i.Active||i.Overheated||i.Mutation is not null||i.ChargeTypeId is not null||participant.ModuleOverloadExperiment.Contains(i.Id)||participant.WeaponOverloadExperiment.Contains(i.Id)))
                throw new EngineException("NATIVE_BREACH_CONTROL_SELECTION","Inactive cold fixed uncharged control sources required.");
            var emergencyItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Array(store.Read("typeDogma",i.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==EveEmergencyHullEnergizer.EffectId)).ToArray();
            var reactiveItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Array(store.Read("typeDogma",i.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==EveReactiveArmor.EffectId)).ToArray();
            if(reactiveItems.Length==0?participant.ReactiveArmorPolicy is not null:participant.ReactiveArmorPolicy!=NativeReactiveArmor.Policy)
                throw new EngineException("NATIVE_REACTIVE_ARMOR_POLICY","Native reactive armor requires its explicit applied-armor paid-cycle redistribution experiment.");
            if(reactiveItems.Any(i=>i.Active||i.Overheated||i.Mutation is not null||i.ChargeTypeId is not null||participant.ChargeOptions.ContainsKey(i.Id)||participant.ScriptOptions.ContainsKey(i.Id)))
                throw new EngineException("NATIVE_REACTIVE_ARMOR_SELECTION","Inactive cold uncharged fixed reactive armor sources required.");
            if(emergencyItems.Length==0?participant.EmergencyHullPolicy is not null:participant.EmergencyHullPolicy!=NativeEmergencyHull.Policy)
                throw new EngineException("NATIVE_EMERGENCY_HULL_POLICY","Online emergency hull energizers require an explicit single-use cycle-end burnout experiment, with no unrelated policy.");
            if(emergencyItems.Any(i=>i.Overheated||i.ChargeTypeId is not null))
                throw new EngineException("NATIVE_EMERGENCY_HULL_SELECTION","Cold uncharged emergency hull energizer required.");
            var phenomenaItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==1815).ToArray();
            if(phenomenaItems.Length==0?participant.PhenomenaPolicy is not null:participant.PhenomenaPolicy!=NativePhenomena.Policy)
                throw new EngineException("NATIVE_PHENOMENA_POLICY","Every online phenomena generator requires the explicit snapshot/detached reception experiment, with no unrelated policy.");
            if(phenomenaItems.Length!=0&&participant.SharedFuelExperiment is null)
                throw new EngineException("PHENOMENA_SHARED_FUEL_REQUIRED","Phenomena require source-bound shared physical fuel bays and routes; capacitor-only activation is not admitted.");
            if(phenomenaItems.Any(i=>i.Active||i.Overheated||i.Mutation is not null||i.ChargeTypeId is not null||participant.ChargeOptions.ContainsKey(i.Id)||participant.ScriptOptions.ContainsKey(i.Id)
                ||participant.ModuleOverloadExperiment.Contains(i.Id)||participant.WeaponOverloadExperiment.Contains(i.Id)))
                throw new EngineException("NATIVE_PHENOMENA_SELECTION","Fixed inactive cold unmutated uncharged phenomena source required.");
            var burstProjectorItems=fit.Items.Where(i=>i.Online&&(SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==842
                ||SdeCompiler.Array(store.Read("typeDogma",i.TypeId),"dogmaEffects").Any(e=>EveBurstProjector.Recognized(SdeCompiler.Integer(e,"effectID"))))).ToArray();
            if(burstProjectorItems.Length==0?participant.BurstProjectorPolicy is not null:participant.BurstProjectorPolicy!=NativeBurstProjector.Policy)
                throw new EngineException("NATIVE_BURST_PROJECTOR_POLICY","Every online burst projector requires the native warning-end detached ship-snapshot experiment, with no unrelated policy.");
            if(burstProjectorItems.Length!=0&&participant.SharedFuelExperiment is null)
                throw new EngineException("BURST_PROJECTOR_SHARED_FUEL_REQUIRED","Burst projectors require shared physical fuel bays and source-bound routes; capacitor-only activation is not admitted.");
            if(burstProjectorItems.Any(i=>!NativeBurstProjector.ReviewedType(i.TypeId)||i.Active||i.Overheated||i.Mutation is not null||i.ChargeTypeId is not null
                ||participant.ChargeOptions.ContainsKey(i.Id)||participant.ScriptOptions.ContainsKey(i.Id)
                ||participant.ModuleOverloadExperiment.Contains(i.Id)||participant.WeaponOverloadExperiment.Contains(i.Id)))
                throw new EngineException("NATIVE_BURST_PROJECTOR_SELECTION","Reviewed inactive cold unmutated uncharged projector sources are required, without charge, script or heat variants.");
            var jumpItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID") is 1189 or 1533 or 4769).ToArray();
            var capitalJump=jumpItems.Any(i=>SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==4769);
            var jumpPolicy=capitalJump?jumpItems.Any(i=>i.TypeId==83485)?CapitalMicroJump.FieldPolicy:CapitalMicroJump.SinglePolicy:
                jumpItems.Any(i=>SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==1533)?GroupMicroJump.Policy:NativeShipMicroJump.Policy;
            if(jumpItems.Length==0?participant.ShipMicroJumpExperiment is not null:participant.ShipMicroJumpExperiment is null||participant.ShipMicroJumpExperiment.Facing is null||
                (jumpPolicy==GroupMicroJump.Policy?!GroupMicroJump.KnownPolicy(participant.ShipMicroJumpExperiment.Policy)||participant.ShipMicroJumpExperiment.Policy==CapitalMicroJump.FieldPolicy:participant.ShipMicroJumpExperiment.Policy!=jumpPolicy))
                throw new EngineException("NATIVE_SHIP_MJD_POLICY","Online ship microjump drives require an explicit lifecycle experiment and initial facing, with no unrelated experiment.");
            if(jumpItems.Any(i=>i.Overheated||i.ChargeTypeId is not null||capitalJump&&(i.Active||i.Mutation is not null)))throw new EngineException("NATIVE_SHIP_MJD_SELECTION","Cold uncharged microjump source required; capital sources must also be inactive and unmutated.");
            var automaticItems=fit.Items.Where(i=>i.Online&&i.ChargeTypeId is int c&&NativeAutoTargeting.Group(SdeCompiler.Integer(store.Read("types",c),"groupID"))).ToArray();
            if(automaticItems.Length!=0&&participant.AutoTargetingPolicy!=NativeAutoTargeting.Policy)
                throw new EngineException("EVE_AUTO_TARGETING_RUNTIME_UNSUPPORTED","Automatic acquisition requires its exact explicit prior-paid-shot nearest-visible experiment policy.");
            if(automaticItems.Length==0&&participant.AutoTargetingPolicy is not null)
                throw new EngineException("AUTO_TARGETING_POLICY","Automatic acquisition policy cannot be attached to unrelated ammunition.");
            if(automaticItems.Any(i=>i.Active||i.Overheated||i.Mutation is not null||participant.ChargeOptions.ContainsKey(i.Id)||participant.ScriptOptions.ContainsKey(i.Id)
                ||participant.ModuleOverloadExperiment.Contains(i.Id)||participant.WeaponOverloadExperiment.Contains(i.Id))
                ||participant.ChargeOptions.Any(o=>o.Value is not null&&o.Value.Any(t=>NativeAutoTargeting.Group(SdeCompiler.Integer(store.Read("types",t),"groupID")))))
                throw new EngineException("AUTO_TARGETING_FIXED_SOURCE","Cold fixed automatic charges required; conventional charge exchange cannot silently change acquisition policy.");
            var probeItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==481).ToArray();
            var warpProbeItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==589).ToArray();
            if(participant.WarpProbeExperiment is not null&&(!WarpProbes.KnownPolicy(participant.WarpProbeExperiment.Policy)||warpProbeItems.Length!=1||warpProbeItems[0].ChargeTypeId is null||warpProbeItems[0].Overheated||participant.AmmunitionCargo is null))throw new EngineException("WARP_PROBE_EXPERIMENT_INPUT","Explicit fixed cold native warp probe and shared cargo required.");
            if(participant.StasisProbeExperiment is not null&&(!StasisProbes.KnownPolicy(participant.StasisProbeExperiment.Policy)||participant.WarpProbeExperiment is not null||warpProbeItems.Length!=1||warpProbeItems[0].ChargeTypeId is null||warpProbeItems[0].Overheated||participant.AmmunitionCargo is null))throw new EngineException("STASIS_PROBE_EXPERIMENT_INPUT","Explicit fixed cold stasis probe and shared cargo required.");
            if(participant.WarpProbeExperiment is null&&participant.StasisProbeExperiment is null&&warpProbeItems.Length!=0)
                throw new EngineException("EVE_DEPLOYED_PROBE_RUNTIME_UNSUPPORTED","Sphere-launcher loading is supported; consumable probe entities and their warp-disruption or stasis field lifecycles are not yet admitted.");
            if(participant.ProbeExperiment is not null&&(participant.ProbeExperiment.Policy!=ProbeRuntime.Policy||probeItems.Length!=1||probeItems[0].ChargeTypeId is null||participant.AmmunitionCargo is null))throw new EngineException("PROBE_EXPERIMENT_INPUT","One native loaded probe launcher and explicit shared cargo required.");
            if(participant.ProbeExperiment is null&&probeItems.Any(i=>i.Active))
                throw new EngineException("EVE_PROBE_RUNTIME_UNSUPPORTED","Probe loading is supported; probe deployment and scanning are not simulated.");
            _=EveFighterBattle.ResolvePolicies(fit,participant.FighterExperiment,participant.FighterExperiments);
            if(fit.Fighters.Count!=0){
                if(fit.Fighters.Any(f=>f.Deployed))throw new EngineException("NATIVE_FIGHTER_INITIAL_STATE","Native fighter roster starts in bay.");
            }
            var hasVorton=fit.Items.Any(i=>i.Online&&i.ChargeTypeId is not null&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==4060);
            if(hasVorton?participant.VortonPolicy!=NativeVorton.Policy:participant.VortonPolicy is not null)throw new EngineException("NATIVE_VORTON_POLICY","Loaded Vorton requires an explicit native selection policy.");
            var hasBomb=fit.Items.Any(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==862);
            if(hasBomb?participant.BombPolicy is not (NativeBomb.Policy or NativeBomb.VoidPolicy or NativeBomb.LockbreakerPolicy or NativeBomb.MixedUtilityPolicy):participant.BombPolicy is not null)throw new EngineException("NATIVE_BOMB_POLICY","Explicit damage bomb experiment policy required.");
            var hasSmartbomb=fit.Items.Any(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==72);
            if(hasSmartbomb?participant.SmartbombPolicy!=NativeSmartbomb.Policy:participant.SmartbombPolicy is not null)
                throw new EngineException("NATIVE_SMARTBOMB_POLICY","Explicit smartbomb experiment policy required exactly when native smartbombs are present.");
            var hasEntropic=fit.Items.Any(i=>i.Online&&i.ChargeTypeId is not null&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==1986);
            if(hasEntropic?participant.EntropicPolicy!=NativeEntropic.Policy:participant.EntropicPolicy is not null)
                throw new EngineException("NATIVE_ENTROPIC_POLICY","Loaded native disintegrators require an explicit lifecycle policy.");
            if((fit.TacticalModeTypeId is not null||SdeCompiler.Integer(store.Read("types",fit.ShipTypeId),"groupID")==1305)
                ?participant.TacticalModePolicy!=EveTacticalModeGraph.Policy:participant.TacticalModePolicy is not null)
                throw new EngineException("EVE_BATTLE_MODE_UNSUPPORTED","Native tactical modes require an explicit admitted runtime policy.");
            var injectors=fit.Items.Where(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==76).ToArray();
            if(injectors.Length==0?participant.CapacitorInjectionPolicy is not null:participant.CapacitorInjectionPolicy!=NativeCapacitorInjector.Policy)
                throw new EngineException("NATIVE_INJECTOR_POLICY","Native capacitor injectors require the explicit fixed-charge post-payment/reload policy.");
            if(injectors.Any(i=>i.ChargeTypeId is null||participant.ChargeOptions.ContainsKey(i.Id)||participant.ScriptOptions.ContainsKey(i.Id)))
                throw new EngineException("NATIVE_INJECTOR_FIXED_CHARGE","An installed booster charge type is required; runtime charge/script switching is not admitted.");
            var focused=fit.Items.Where(i=>i.Online&&i.ChargeTypeId is not null&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==899).ToArray();
            if(participant.FocusedInterdictionExperiments is null||!focused.Select(i=>i.Id).Order(StringComparer.Ordinal).SequenceEqual(participant.FocusedInterdictionExperiments.Keys.Order(StringComparer.Ordinal))
                ||participant.FocusedInterdictionExperiments.Values.Any(v=>v!=NativeFocusedInterdiction.Policy))
                throw new EngineException("HIC_SCRIPT_RUNTIME_UNSUPPORTED","Every focused generator requires explicit "+NativeFocusedInterdiction.Policy+"; no unrelated entries.");
            if(focused.Any(i=>participant.ChargeOptions.ContainsKey(i.Id)))
                throw new EngineException("HIC_FIXED_SCRIPT_REQUIRED","Focused modules require typed script exchange; ordinary charge exchange is not admitted.");
            var burstItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==1770).ToArray();
            var jammerItems=fit.Items.Where(i=>i.Online&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==80).ToArray();
            if(jammerItems.Length==0?participant.BurstJammerPolicy is not null:participant.BurstJammerPolicy!=NativeBurstJammer.Policy)
                throw new EngineException("NATIVE_BURST_JAMMER_POLICY","Online burst jammers require the explicit ship-only instantaneous lockbreak experiment.");
            if(jammerItems.Any(i=>i.Mutation is not null||i.ChargeTypeId is not null||participant.ModuleOverloadExperiment.Contains(i.Id)||participant.WeaponOverloadExperiment.Contains(i.Id)))
                throw new EngineException("NATIVE_BURST_JAMMER_FIXED_SOURCE","Cold unmutated uncharged burst sources required; heat needs separate qualification.");
            if(burstItems.Length==0?participant.CommandBurstExperiment is not null:participant.CommandBurstExperiment!=NativeCommandBurst.SelectionPolicy(burstItems.SelectMany(i=>new[]{i.ChargeTypeId??0}.Concat(participant.ChargeOptions.GetValueOrDefault(i.Id)??[]))))
                throw new EngineException("COMMAND_BURST_POLICY","Native bursts require the selected source policy; capacity charges additionally require the explicit preserve-absolute/clamp experiment.");
            if(burstItems.Any(i=>i.Active||i.Overheated||i.Mutation is not null||participant.ScriptOptions.ContainsKey(i.Id)||participant.ModuleOverloadExperiment.Contains(i.Id)||participant.WeaponOverloadExperiment.Contains(i.Id)))
                throw new EngineException("COMMAND_BURST_FIXED_SOURCE_REQUIRED","Cold sources required; no initial activation, heat, mutation or script exchange.");
            DoomsdayBinding? doomsday=null;
            if(participant.DoomsdayExperiment is {} experiment){
                var items=fit.Items.Where(i=>i.Online&&i.TypeId is 24550 or 24552 or 24554 or 23674).ToArray();
                if(items.Length!=1||experiment.Policy!=Doomsdays.Policy)throw new EngineException("DOOMSDAY_POLICY","One targeted module and explicit runtime experiment required.");
                if(participant.WeaponOverloadExperiment.Contains(items[0].Id)||participant.ModuleOverloadExperiment.Contains(items[0].Id)||participant.ChargeOptions.ContainsKey(items[0].Id)||participant.ScriptOptions.ContainsKey(items[0].Id))throw new EngineException("DOOMSDAY_FIXED_INPUT","Doomsday source switching and overheating are not admitted.");
                var doomsdayInput=EveDoomsdayInputs.Compile(store,fit,items[0].Id);doomsday=new(doomsdayInput,Wire.Clone(experiment));
            }
            TransportDoomsdayBinding? transport=null;
            if(participant.TransportDoomsdayExperiment is {} transportExperiment){
                var items=fit.Items.Where(i=>i.Online&&i.TypeId==40634).ToArray();
                if(items.Length!=1||transportExperiment.Policy!=TransportDoomsdays.Policy)throw new EngineException("TRANSPORT_POLICY","One transport source and explicit development policy required.");
                if(participant.WeaponOverloadExperiment.Contains(items[0].Id)||participant.ModuleOverloadExperiment.Contains(items[0].Id)||participant.ChargeOptions.ContainsKey(items[0].Id)||participant.ScriptOptions.ContainsKey(items[0].Id))throw new EngineException("TRANSPORT_FIXED_INPUT","Source switching and overheating are not admitted.");
                transport=new(EveTransportDoomsdayInputs.Compile(store,fit,items[0].Id),Wire.Clone(transportExperiment));
            }
            BeamDoomsdayBinding? beam=null;
            if(participant.BeamDoomsdayExperiment is {} beamExperiment){
                var items=fit.Items.Where(i=>i.Online&&i.TypeId is 40631 or 41439 or 41440 or 41441 or 40632 or 41442 or 41443 or 41444 or 40633 or 77398 or 77399 or 77400 or 77401).ToArray();
                if(items.Length!=1)throw new EngineException("BEAM_POLICY","One beam module and explicit experimental policy required.");
                if(participant.WeaponOverloadExperiment.Contains(items[0].Id)||participant.ModuleOverloadExperiment.Contains(items[0].Id)||participant.ChargeOptions.ContainsKey(items[0].Id)||participant.ScriptOptions.ContainsKey(items[0].Id))throw new EngineException("BEAM_FIXED_INPUT","Beam source switching and overheating are not admitted.");
                beam=items[0].TypeId is >=77398 and <=77401?new(null,Wire.Clone(beamExperiment)){DisruptiveInput=EveDisruptiveLanceInputs.Compile(store,fit,items[0].Id)}
                    :items[0].TypeId==40633?new(null,Wire.Clone(beamExperiment)){ConeInput=EveConeDoomsdayInputs.Compile(store,fit,items[0].Id)}
                    :new(EveBeamDoomsdayInputs.Compile(store,fit,items[0].Id),Wire.Clone(beamExperiment));
                beam.Validate();
            }
            var burstInputs=burstItems.ToDictionary(i=>i.Id,i=>EveCommandBurst.Compile(store,fit,i.Id));
            if(fit.Items.Any(i=>i.Online&&SdeCompiler.Array(store.Read("typeDogma",i.TypeId),"dogmaEffects").Any(e=>EveStaticJumpPortal.Recognized(SdeCompiler.Integer(e,"effectID")))))
                throw new EngineException("EVE_JUMP_PORTAL_RUNTIME_UNSUPPORTED","Static self restrictions do not grant portal payment, fuel or cross-system transport execution.");
            NativeCommandBurst.ValidateOnlineLimits(burstInputs);
            var trackingIds=fit.Items.Where(i=>i.Online&&EveRemoteTracking.IsModule(store,i.TypeId)).Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
            var armed=fit.Items.Where(i=>i.Online&&i.ChargeTypeId is not null&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID") is not (512 or 481 or 589 or 862 or 76 or 483 or 899 or 1770 or 4807 or 1156 or 1199 or 1697 or 1698)&&!EveDisruption.IsModule(store,i.TypeId)&&!EveSensorBoost.IsModule(store,i.TypeId)&&!EveWeaponComputer.IsModule(store,i.TypeId)&&!trackingIds.Contains(i.Id)).Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
            if(fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated||i.Active&&!i.Online))
                throw new EngineException("EVE_BATTLE_UNSUPPORTED","Cold fixed fittings only; boosters and invalid online state need additional runtime adapters.");
            if(fit.Drones.Count!=0){
                if(participant.DroneExperiment is null)throw new EngineException("EVE_BATTLE_UNSUPPORTED","Native drones require an explicit runtime experiment.");
                NativeDroneRuntime.ValidatePolicy(participant.DroneExperiment!);
                if(fit.Drones.Any(d=>d.Deployed))throw new EngineException("NATIVE_DRONE_INITIAL_STATE","The native drone experiment starts in bay.");
            }else if(participant.DroneExperiment is not null)throw new EngineException("NATIVE_DRONE_POLICY","Drone experiment requires a nonempty roster.");
            var calculator=new EveFitting(store);
            var inactive=calculator.Analyze(fit with{Items=fit.Items.Select(i=>i with{Active=false}).ToList()});
            var propulsionIds=fit.Items.Where(i=>i.Online&&inactive.Coverage.Any(e=>e.SourceId=="module."+i.Id&&e.Status is "inactive_state" or "applied_static"&&e.EffectId is 6730 or 6731)).Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
            var hardenerIds=fit.Items.Where(i=>i.Online&&inactive.Coverage.Any(e=>e.SourceId=="module."+i.Id&&EveHardenerAdapter.Recognized(e.EffectId))).Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
            var localSensorIds=fit.Items.Where(i=>i.Online&&inactive.Coverage.Any(e=>e.SourceId=="module."+i.Id&&EveLocalSensorBoost.Recognized(e.EffectId))).Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
            var computerIds=fit.Items.Where(i=>i.Online&&inactive.Coverage.Any(e=>e.SourceId=="module."+i.Id&&EveWeaponComputer.Recognized(e.EffectId))).Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
            var supported=armed.Union(trackingIds).Union(jammerItems.Select(i=>i.Id)).Union(warpProbeItems.Select(i=>i.Id)).Union(participant.ProbeExperiment is null?Array.Empty<string>():probeItems.Select(i=>i.Id)).Union(inactive.CapacitorInjectors.Keys).Union(inactive.BombLaunchers.Keys).Union(inactive.Smartbombs.Keys).Union(inactive.Repairs.Keys).Union(inactive.Ewar.Keys).Union(inactive.Disruption.Keys).Union(inactive.Energy.Keys).Union(inactive.SensorBoosts.Keys).Union(inactive.Ecm.Keys).Union(inactive.WarpDisruption.Keys).ToHashSet(StringComparer.Ordinal);
            if(fit.Items.Any(i=>i.Active&&!supported.Contains(i.Id)&&!focused.Any(f=>f.Id==i.Id)&&!propulsionIds.Contains(i.Id)&&!hardenerIds.Contains(i.Id)&&!emergencyItems.Any(e=>e.Id==i.Id)&&!localSensorIds.Contains(i.Id)&&!computerIds.Contains(i.Id)&&!jumpItems.Any(j=>j.Id==i.Id)&&!inactive.WarpStabilizers.ContainsKey(i.Id)&&!inactive.Nullifiers.ContainsKey(i.Id)&&!inactive.InterdictionEmitters.ContainsKey(i.Id)))
                throw new EngineException("EVE_BATTLE_UNSUPPORTED","Only admitted weapons, repairs, propulsion, conventional hardeners and targeted EWAR inputs can be assembled.");
            var activeFit=fit with{Items=fit.Items.Select(i=>i with{Active=supported.Contains(i.Id)&&!jammerItems.Any(j=>j.Id==i.Id)}).ToList()};
            activeFits.Add(participant.Id,activeFit);
            var analysis=calculator.Analyze(activeFit);
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")
                ||analysis.Motion is null||analysis.SignatureRadiusMeters is null||analysis.Capacitor is null||analysis.ShieldRecharge is null||analysis.Defense is null)
                throw FitNotReady(request,participant,analysis,"Admitted fitting, defense, motion, signature and recharge inputs required.");
            if(!inactive.StaticCoverageComplete||inactive.Errors.Count!=0)throw FitNotReady(request,participant,inactive,"Inactive fitting must also be admitted.");
            var ancillaryIds=analysis.Repairs.Where(p=>NativeAncillaryRepair.Recognized(p.Value.EffectId)).Select(p=>p.Key).ToHashSet(StringComparer.Ordinal);
            if(participant.AncillaryRepairPolicy is not null&&(ancillaryIds.Count==0||
                participant.AncillaryRepairPolicy!=NativeAncillaryRepair.SelectionPolicy(ancillaryIds.Select(id=>analysis.Repairs[id].EffectId))))
                throw new EngineException("NATIVE_ANCILLARY_POLICY","The selected ancillary experiment must cover exactly the admitted local and remote families.");
            var mutadaptiveIds=analysis.Repairs.Where(p=>p.Value.EffectId==7166).Select(p=>p.Key).ToHashSet(StringComparer.Ordinal);
            if(participant.MutadaptiveRepairPolicy is not null&&(mutadaptiveIds.Count==0||participant.MutadaptiveRepairPolicy!=NativeMutadaptiveRepair.Policy))
                throw new EngineException("NATIVE_MUTADAPTIVE_POLICY","The completed-cycle policy must select exactly the admitted mutadaptive family.");
            foreach(var repair in analysis.Repairs.Values)EveRepairs.RequireRuntime(repair,participant.AncillaryRepairPolicy,participant.MutadaptiveRepairPolicy);
            EveWeaponBatteryAdapter.RequireFixedAttributes(inactive,analysis,"EVE_BATTLE_DYNAMIC_UNSUPPORTED");
            if(participant.StabilizerCooldownExperiments is null||!participant.StabilizerCooldownExperiments.Keys.Order(StringComparer.Ordinal).SequenceEqual(analysis.WarpStabilizers.Keys.Order(StringComparer.Ordinal))||participant.StabilizerCooldownExperiments.Values.Any(v=>v!="planned_effect_end"))throw new EngineException("STABILIZER_COOLDOWN_POLICY","Every online stabilizer requires the explicit planned_effect_end cooldown experiment, with no unrelated entries.");
            if(participant.NullifierCooldownExperiments is null||!participant.NullifierCooldownExperiments.Keys.Order(StringComparer.Ordinal).SequenceEqual(analysis.Nullifiers.Keys.Order(StringComparer.Ordinal))||participant.NullifierCooldownExperiments.Values.Any(v=>v!="planned_effect_end"))throw new EngineException("NULLIFIER_COOLDOWN_POLICY","Every online nullifier requires planned_effect_end with no unrelated entries.");
            if(participant.InterdictionEmitterExperiments is null||!participant.InterdictionEmitterExperiments.Keys.Order(StringComparer.Ordinal).SequenceEqual(analysis.InterdictionEmitters.Keys.Order(StringComparer.Ordinal))||participant.InterdictionEmitterExperiments.Values.Any(v=>v!="nullsec_paid_cycle"))throw new EngineException("HIC_FIELD_POLICY","Each emitter requires explicit nullsec_paid_cycle selection.");
            if(hasBomb&&inactive.BombLaunchers.Count==0)throw new EngineException("NATIVE_BOMB_INPUT","Loaded bomb source required.");
            if(inactive.BombLaunchers.Values.Any(b=>b.Payload.Kind=="energy"&&b.Payload.TypeId!=27924))throw new EngineException("NATIVE_BOMB_GEOMETRY_UNSUPPORTED","Focused Void requires a separately validated receiver geometry policy.");
            if(hasBomb&&participant.BombPolicy!=NativeBomb.RequiredPolicy(inactive.BombLaunchers.Values))throw new EngineException("NATIVE_BOMB_POLICY","Explicit policy must cover every fitted bomb payload.");
            if(!participant.Supplies.Keys.Order(StringComparer.Ordinal).SequenceEqual(armed.Union(breacherItems.Select(i=>i.Id)).Union(defenderItems.Select(i=>i.Id)).Union(warpProbeItems.Select(i=>i.Id)).Union(participant.ProbeExperiment is null?Array.Empty<string>():probeItems.Select(i=>i.Id)).Union(analysis.BombLaunchers.Keys).Union(analysis.CapacitorInjectors.Keys).Union(ancillaryIds).Union(burstInputs.Keys).Order(StringComparer.Ordinal)))throw new EngineException("WEAPON_BATTERY_SUPPLIES","Supplies must cover exactly admitted loaded weapons, pods, Defenders, bombs, capacitor injectors and ancillary repairs.");
            var weaponSupplies=participant.Supplies.Where(p=>armed.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value);
            var node="ship."+participant.Id;EveWeaponBatteryInput? battery=null;
            var crystals=EveCrystals.Installations(analysis,participant.CrystalExperiment);
            if(crystals.Keys.Any(participant.ChargeOptions.ContainsKey))throw new EngineException("EVE_CRYSTAL_EXCHANGE_UNSUPPORTED","Crystal instances require a dedicated exchange lifecycle; consumable charge switching cannot move them.");
            if(armed.Count!=0)battery=EveWeaponBatteryAdapter.Compile(store,analysis with{BombLaunchers=[]},Wire.Hash(fit),"weapons."+participant.Id,weaponSupplies,participant.VortonPolicy,crystals,participant.AutoTargetingPolicy);

            var breacherPods=breacherItems.ToDictionary(i=>i.Id,i=>EveBreacherPod.Compile(store,activeFit,i.Id),StringComparer.Ordinal);
            var defenders=defenderItems.ToDictionary(i=>i.Id,i=>EveDefenderInputs.Compile(store,activeFit,i.Id),StringComparer.Ordinal);
            var ancillaryGraph=ancillaryIds.Count+mutadaptiveIds.Count==0?null:calculator.Compile(activeFit).ExportGraph().Graph;
            var ancillaryRepairs=ancillaryIds.ToDictionary(id=>id,id=>NativeAncillaryRepair.Compile(ancillaryGraph!,id,analysis.Repairs[id].EffectId,analysis.Repairs[id].Ancillary!.ChargeTypeId!.Value),StringComparer.Ordinal);
            var mutadaptiveRepairs=mutadaptiveIds.ToDictionary(id=>id,id=>NativeMutadaptiveRepair.Compile(ancillaryGraph!,id),StringComparer.Ordinal);
            var cargo=participant.AmmunitionCargo is null?null:EveAmmoCargo.Compile(store,analysis,participant.AmmunitionCargo,participant.Supplies,burstInputs,breacherPods,defenders);
            if(ancillaryRepairs.Count!=0&&(cargo is null||ancillaryRepairs.Any(p=>!participant.Supplies.TryGetValue(p.Key,out var supply)||supply is null||supply.Reserve!=0
                ||!participant.AmmunitionCargo!.ContainsKey(p.Value.ChargeTypeId)||participant.ChargeOptions.ContainsKey(p.Key)||participant.ScriptOptions.ContainsKey(p.Key))))
                throw new EngineException("NATIVE_ANCILLARY_SUPPLIES","Ancillary repairs require fixed fuel selection, a shared cargo pool and no private reserve or fuel variants.");
            if(!analysis.Attributes.TryGetValue("ship/76",out var lockRange)||lockRange.UnitId!=1||lockRange.Value<=0)
                throw new EngineException("EVE_BATTLE_LOCK_RANGE","Explicit fitted target range in meters required.");
            if(battery is not null&&battery.ActiveFitHash!=analysis.FitHash)throw new EngineException("EVE_BATTLE_BINDING","Ship and battery must derive from the same active fitting.");
            var attrs=new AttributeObject{Id=node,Kind="ship"};
            string Add(string key,double value,string unit){attrs.Attributes.Add(key,new(unit,new(){Value=value,Unit=unit}));return node+"/"+key;}
            var abilities=battery is null?new List<AbilityDefinition>():Wire.Clone(battery.Abilities);
            if(doomsday is {} dd){
                var p=dd.Input.Parameters;var prefix="doomsday."+dd.Input.ModuleId+".";
                abilities.Add(new(){Id=dd.Input.ModuleId,Mechanism="doomsday",DamageProfile=p.Damage,Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",p.CycleUs/1e6,"s"),["damage"]=Add(prefix+"damage",p.Damage.Components().Values.Sum(),"hp"),
                        ["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"range",dd.Experiment.RangeMeters,"m")}});
            }
            if(transport is {} td){
                var p=td.Input.Parameters;var prefix="transport."+td.Input.ModuleId+".";
                abilities.Add(new(){Id=td.Input.ModuleId,Mechanism="transportDoomsday",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",(p.CycleUs+p.ReactivationDelayUs)/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"range",p.SourceRangeMeters,"m")}});
            }
            if(beam is {} bd){
                var p=bd.Parameters;var prefix="beam."+bd.ModuleId+".";
                abilities.Add(new(){Id=bd.ModuleId,Mechanism="beamDoomsday",DamageProfile=p.DamageAttributesHP,Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",(p.CycleUs+p.ReactivationDelayUs)/1e6,"s"),["damage"]=Add(prefix+"damage",p.DamageAttributesHP.Components().Values.Sum(),"hp"),
                        ["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"range",p.SourceRangeMeters,"m")}});
            }
            foreach(var (id,inputBurst) in burstInputs){
                var p=inputBurst.Parameters;var supply=participant.Supplies[id]??throw new EngineException("COMMAND_BURST_SUPPLY","Explicit finite supply required.");var prefix="commandBurst."+id+".";
                ReloadSystem.ValidateDefinition(new(p.MagazineCapacity,p.ReloadUs,supply.AutomaticReload),supply.Loaded,supply.Reserve);
                abilities.Add(new(){Id=id,Mechanism="commandBurst",Ammo=supply.Loaded,AmmoPerActivation=1,
                    Reload=new(p.MagazineCapacity,supply.Reserve,Add(prefix+"reload",p.ReloadUs/1e6,"s"),supply.AutomaticReload),
                    Stats=new(){["cycle"]=Add(prefix+"cycle",p.CycleUs/1e6,"s"),["range"]=Add(prefix+"range",p.RangeMeters,"m"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj")},
                    Effects=p.Effects.Select(e=>new EffectDefinition{Id=e.RuleId,Channel=e.Channel,CommandBurst=e.CommandBurst,DurationRef=Add(prefix+e.RuleId+".duration",e.DurationUs/1e6,"s"),ChanceRef=Add(prefix+e.RuleId+".chance",1,"scalar"),PercentRef=Add(prefix+e.RuleId+".strength",e.Percent,"scalar")}).ToList()});
            }
            var focusedInputs=new Dictionary<string,EveFocusedInterdictionInput>();
            foreach(var item in focused){
                var compiled=EveFocusedInterdictionInputs.Compile(store,activeFit,item.Id,EveFocusedInterdictionInputs.PaymentPolicy);
                EveFocusedInterdictionInputs.Verify(store,compiled);focusedInputs.Add(item.Id,compiled);
                var p=compiled.Parameters;var prefix="focused."+item.Id+".";var cycle=Add(prefix+"cycle",p.CycleUs/1e6,"s");
                abilities.Add(new(){Id=item.Id,Mechanism="effect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=cycle,["capacitorCost"]=Add(prefix+"cost",compiled.Payment.ModuleCostGJ,"gj"),["range"]=Add(prefix+"range",p.RangeMeters,"m")},
                    Effects=[new(){Id="focused",Channel=EffectChannel.WarpScrambleStatus,DurationRef=cycle,ChanceRef=Add(prefix+"chance",1,"scalar"),MaintainRange=true,
                        WarpStrengthRef=Add(prefix+"strength",p.WarpStrength,"scalar"),FocusedInterdiction=new(compiled.TargetEffectId,p.GateStrength,p.TargetVelocityMultiplier,p.ModuleBlockStrength),
                        Scrambler=compiled.TargetEffectId==6848?WarpScrambler.Payload(p.ModuleBlockStrength,p.TargetVelocityMultiplier):null},
                        new(){Id="source",Channel=EffectChannel.RemoteRepairInhibit,IntrinsicSourceRestriction=true,DurationMode="paid_cycle",ChanceRef=node+"/"+prefix+"chance"}]});
            }
            var shipJumps=new Dictionary<string,EveShipMicroJumpInput>();
            foreach(var item in jumpItems){
                var compiled=SdeCompiler.Integer(store.Read("types",item.TypeId),"groupID") switch{4769=>EveCapitalMicroJump.Compile(store,activeFit,item.Id),1533=>EveGroupMicroJump.Compile(store,activeFit,item.Id),_=>EveShipMicroJump.Compile(store,activeFit,item.Id)};shipJumps.Add(item.Id,compiled);
                if(compiled.Settings.Group is not null&&GroupMicroJump.CarriesScannerProbes(participant.ShipMicroJumpExperiment!.Policy)&&!compiled.Description.Contains("all drones, fighters, probes and bombs",StringComparison.Ordinal))throw new EngineException("MJFG_PROBE_SOURCE","Native probe passenger description required.");
                var p=GroupMicroJump.WithPolicy(compiled.Settings,participant.ShipMicroJumpExperiment!.Policy);var prefix="shipJump."+item.Id+".";
                abilities.Add(new(){Id=item.Id,Mechanism="shipMicroJump",Ammo=0,AmmoPerActivation=0,ShipJump=p,
                    Stats=new(){["cycle"]=Add(prefix+"preparation",p.PreparationUs/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"selfRange",0,"m")}});
            }
            if(cargo is not null)abilities=abilities.Select(a=>a.Reload is null?a:a with{Reload=a.Reload with{CargoKey=EveAmmoCargo.PoolKey(burstInputs.TryGetValue(a.Id,out var burst)?burst.ChargeTypeId:analysis.Weapons[a.Id].ChargeTypeId)}}).ToList();
            foreach(var (id,pod) in breacherPods){
                var p=pod.Parameters;var supply=participant.Supplies[id]??throw new EngineException("BREACHER_SUPPLIES","Explicit finite pod supply required.");
                ReloadSystem.ValidateDefinition(new(p.MagazineCapacity,p.ReloadUs,supply.AutomaticReload),supply.Loaded,supply.Reserve);
                var prefix="breacher."+id+".";
                abilities.Add(new(){Id=id,Mechanism="breacherPod",Breacher=p,Ammo=supply.Loaded,AmmoPerActivation=1,
                    Reload=new(p.MagazineCapacity,supply.Reserve,Add(prefix+"reload",p.ReloadUs/1e6,"s"),supply.AutomaticReload,cargo is null?null:EveAmmoCargo.PoolKey(p.PodTypeId)),
                    Stats=new(){["cycle"]=Add(prefix+"cycle",p.CycleUs/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"range",p.RangeMeters,"m"),
                        ["missileSpeed"]=Add(prefix+"speed",p.SpeedMetersPerSecond,"m/s"),["missileHp"]=Add(prefix+"hp",p.ProjectileHitpoints,"hp"),
                        ["missileSignature"]=Add(prefix+"signature",p.SignatureRadiusMeters,"m"),["flightLifetime"]=Add(prefix+"flight",p.FlightLifetimeUs/1e6,"s")}});
            }
            foreach(var (id,defender) in defenders){
                var p=defender.Parameters;var supply=participant.Supplies[id]??throw new EngineException("DEFENDER_SUPPLIES","Explicit finite Defender supply required.");
                if(supply.Reserve!=0||cargo is null)throw new EngineException("DEFENDER_SUPPLIES","Defender uses shared cargo, not a private reserve.");
                ReloadSystem.ValidateDefinition(new(p.MagazineCapacity,p.ReloadUs,supply.AutomaticReload),supply.Loaded,0);
                var prefix="defender."+id+".";
                abilities.Add(new(){Id=id,Mechanism="defender",Defender=p,DamageProfile=p.Damage.Normalize(),Ammo=supply.Loaded,AmmoPerActivation=1,
                    Reload=new(p.MagazineCapacity,0,Add(prefix+"reload",p.ReloadUs/1e6,"s"),supply.AutomaticReload,EveAmmoCargo.PoolKey(p.DefenderTypeId)),
                    Stats=new(){["damage"]=Add(prefix+"damage",p.VolleyDamageHP,"hp"),["cycle"]=Add(prefix+"cycle",p.CycleUs/1e6,"s"),
                        ["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"scanRange",NativeDefender.ScanRangeMeters,"m"),
                        ["missileSpeed"]=Add(prefix+"speed",p.SpeedMetersPerSecond,"m/s"),["missileHp"]=Add(prefix+"hp",p.ProjectileHitpoints,"hp"),
                        ["missileSignature"]=Add(prefix+"signature",p.SignatureRadiusMeters,"m"),["flightLifetime"]=Add(prefix+"flight",p.FlightLifetimeUs/1e6,"s")}});
            }
            if(participant.WarpProbeExperiment is not null){
                var item=warpProbeItems.Single();var source=EveWarpProbe.Read(calculator.Compile(activeFit).ExportGraph().Graph,item.Id);
                var supply=participant.Supplies[item.Id];var key=EveAmmoCargo.PoolKey(source.ProbeTypeId);
                if(supply is null||supply.Reserve!=0||supply.AutomaticReload||cargo is null||cargo.Entries.SingleOrDefault(e=>e.PoolKey==key)?.UnitCubicMeters!=source.ChargeVolumeM3)
                    throw new EngineException("WARP_PROBE_SUPPLIES","Fixed shared cargo, zero private reserve and manual reload required.");
                ReloadSystem.ValidateDefinition(new(source.MagazineCapacity,source.ReloadUs,false,key),supply.Loaded,0);
                var prefix="warpProbe."+item.Id+".";
                abilities.Add(new(){Id=item.Id,Mechanism="warpProbeLauncher",Ammo=supply.Loaded,AmmoPerActivation=1,
                    Reload=new(source.MagazineCapacity,0,Add(prefix+"reload",source.ReloadUs/1e6,"s"),false,key),
                    Stats=new(){["cycle"]=Add(prefix+"cycle",source.CycleUs/1e6,"s"),["range"]=Add(prefix+"range",source.RadiusMeters,"m"),["capacitorCost"]=Add(prefix+"cost",source.CapacitorCostGJ,"gj")}});
                scenario.WarpProbeLaunchers.Add(participant.Id,new(participant.WarpProbeExperiment.Policy,source));
            }
            if(participant.StasisProbeExperiment is {} stasisExperiment){
                var item=warpProbeItems.Single();var source=EveStasisProbe.Read(calculator.Compile(activeFit).ExportGraph().Graph,item.Id);
                var supply=participant.Supplies[item.Id];var key=EveAmmoCargo.PoolKey(source.ProbeTypeId);
                if(supply is null||supply.Reserve!=0||supply.AutomaticReload||cargo is null||cargo.Entries.SingleOrDefault(e=>e.PoolKey==key)?.UnitCubicMeters!=source.ChargeVolumeM3)
                    throw new EngineException("STASIS_PROBE_SUPPLIES","Fixed shared cargo, zero private reserve and manual reload required.");
                ReloadSystem.ValidateDefinition(new(source.MagazineCapacity,source.ReloadUs,false,key),supply.Loaded,0);
                var prefix="stasisProbe."+item.Id+".";
                abilities.Add(new(){Id=item.Id,Mechanism="stasisProbeLauncher",Ammo=supply.Loaded,AmmoPerActivation=1,
                    Reload=new(source.MagazineCapacity,0,Add(prefix+"reload",source.ReloadUs/1e6,"s"),false,key),
                    Stats=new(){["cycle"]=Add(prefix+"cycle",source.CycleUs/1e6,"s"),["range"]=Add(prefix+"range",source.RadiusMeters,"m"),["capacitorCost"]=Add(prefix+"cost",source.CapacitorCostGJ,"gj")}});
                scenario.StasisProbeLaunchers.Add(participant.Id,new(stasisExperiment.Policy,source));
            }
            if(participant.ProbeExperiment is {} probeExperiment){
                var item=probeItems.Single();var probeInput=EveProbeLifetime.Read(calculator.Compile(activeFit).ExportGraph().Graph,item.Id);
                var supply=participant.Supplies[item.Id];var key=EveAmmoCargo.PoolKey(probeInput.ProbeTypeId);
                if(supply is null||supply.Reserve!=0||supply.AutomaticReload||cargo is null||!cargo.Entries.Any(e=>e.PoolKey==key))throw new EngineException("PROBE_SUPPLIES","Explicit loaded count, shared probe pool, no private reserve or automatic reload required.");
                var reload=analysis.Attributes["module."+item.Id+"/1795"];
                if(reload.UnitId!=101||reload.Value<=0||reload.Value>3600000)throw new EngineException("PROBE_RELOAD_SOURCE","Native bounded reload duration required.");
                ReloadSystem.ValidateDefinition(new(probeInput.Settings.MagazineCapacity,(long)Math.Round(reload.Value*1000),false,key),supply.Loaded,0);
                var launchCost=analysis.Attributes["module."+item.Id+"/6"];
                if(launchCost.UnitId!=114||!double.IsFinite(launchCost.Value)||launchCost.Value<0)throw new EngineException("PROBE_DISCHARGE_SOURCE","Native discharge trace in GJ required, including sourced definition zero.");
                var prefix="probe."+item.Id+".";
                abilities.Add(new(){Id=item.Id,Mechanism="probeLauncher",Ammo=supply.Loaded,AmmoPerActivation=1,
                    Reload=new(probeInput.Settings.MagazineCapacity,0,Add(prefix+"reload",reload.Value/1000,"s"),false,key),
                    Stats=new(){["cycle"]=Add(prefix+"cycle",probeInput.Settings.LaunchIntervalUs/1e6,"s"),["range"]=Add(prefix+"range",0,"m"),["capacitorCost"]=Add(prefix+"cost",launchCost.Value,"gj")}});
                scenario.ProbeLaunchers.Add(participant.Id,new(item.Id,probeInput,Wire.Clone(probeExperiment),supply.Loaded+cargo.Entries.Single(e=>e.PoolKey==key).Quantity));
            }
            foreach(var (id,p) in analysis.CapacitorInjectors.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var supply=participant.Supplies[id]??throw new EngineException("NATIVE_INJECTOR_SUPPLIES","Explicit finite injector supply required.");
                ReloadSystem.ValidateDefinition(new(p.MagazineCharges,checked((long)Math.Round(p.ReloadSeconds*1e6)),supply.AutomaticReload),supply.Loaded,supply.Reserve);
                var prefix="injector."+id+".";
                abilities.Add(new(){Id=id,Mechanism="energy",Ammo=supply.Loaded,AmmoPerActivation=1,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",p.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",0,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Energy=new("inject","always",Add(prefix+"amount",p.AmountGj,"gj")),
                    Reload=new(p.MagazineCharges,supply.Reserve,Add(prefix+"reload",p.ReloadSeconds,"s"),supply.AutomaticReload,cargo is null?null:EveAmmoCargo.PoolKey(p.ChargeTypeId))});
            }
            foreach(var (id,p) in analysis.BombLaunchers.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var supply=participant.Supplies[id];var prefix="bomb."+id+".";var b=p.Payload;
                if(supply is null)throw new EngineException("WEAPON_BATTERY_SUPPLIES",id);
                ReloadSystem.ValidateDefinition(new(p.MagazineCharges,checked((long)Math.Round(p.ReloadSeconds*1e6)),supply.AutomaticReload),supply.Loaded,supply.Reserve);
                abilities.Add(new(){Id=id,Mechanism="bomb",Ammo=supply.Loaded,AmmoPerActivation=1,
                    DamageProfile=new(b.Components.Em,b.Components.Explosive,b.Components.Kinetic,b.Components.Thermal),
                    Stats=new(){["damage"]=Add(prefix+"damage",b.VolleyDamage,"hp"),["cycle"]=Add(prefix+"cycle",p.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorPerActivation,"gj"),["range"]=Add(prefix+"radius",b.BlastRadiusMeters,"m")},
                    Bomb=new(Add(prefix+"speed",b.SpeedMetersPerSecond,"m/s"),Add(prefix+"fuse",b.FlightSeconds,"s"),Add(prefix+"hp",b.Defense.TotalHitpoints,"hp"),new(1,1,1,1),new(1,0,0)){Body=NativeBomb.Body(b)},
                    Reload=new(p.MagazineCharges,supply.Reserve,Add(prefix+"reload",p.ReloadSeconds,"s"),supply.AutomaticReload,cargo is null?null:EveAmmoCargo.PoolKey(p.ChargeTypeId))});
            }
            foreach(var (id,p) in analysis.Smartbombs.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var prefix="smartbomb."+id+".";
                abilities.Add(new(){Id=id,Mechanism="pulse",Ammo=0,AmmoPerActivation=0,DamageProfile=new(p.Components.Em,p.Components.Explosive,p.Components.Kinetic,p.Components.Thermal),
                    Stats=new(){["damage"]=Add(prefix+"damage",p.VolleyDamage,"hp"),["cycle"]=Add(prefix+"cycle",p.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"radius",p.RadiusMeters,"m")}});
            }
            foreach(var (id,e) in analysis.InterdictionEmitters.OrderBy(p=>p.Key,StringComparer.Ordinal)){var prefix="emitter."+id+".";
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,Stats=new(){["cycle"]=Add(prefix+"cycle",e.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",e.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=[new(){Id="emission",Channel=EffectChannel.InterdictionEmission,Emitter=new(e.RadiusMeters,e.SignatureBonusPercent),DurationMode="paid_cycle",ChanceRef=Add(prefix+"chance",1,"scalar")}]});
            }
            foreach(var (id,n) in analysis.Nullifiers.OrderBy(p=>p.Key,StringComparer.Ordinal)){var prefix="nullifier."+id+".";
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,Stats=new(){["cycle"]=Add(prefix+"restart",n.NaturalRepeatSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",n.CapacitorPerActivation,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=[new(){Id="nullify",Channel=EffectChannel.InterdictionNullification,BubbleImmunity=1,DurationMode="paid_duration",DurationRef=Add(prefix+"duration",n.DurationSeconds,"s"),ChanceRef=Add(prefix+"chance",1,"scalar")}]});
            }
            foreach(var (id,stabilizer) in analysis.WarpStabilizers.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var prefix="stabilizer."+id+".";
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,Stats=new(){["cycle"]=Add(prefix+"restart",stabilizer.NaturalRepeatSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",stabilizer.CapacitorPerActivation,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=[new(){Id="stabilize",Channel=EffectChannel.WarpStabilization,DurationMode="paid_duration",DurationRef=Add(prefix+"duration",stabilizer.DurationSeconds,"s"),ChanceRef=Add(prefix+"chance",1,"scalar"),WarpStrengthRef=Add(prefix+"strength",stabilizer.Strength,"scalar")}]});
            }
            foreach(var item in jammerItems.OrderBy(i=>i.Id,StringComparer.Ordinal)){
                var graph=calculator.Compile(activeFit).ExportGraph().Graph;
                EveBurstJammer.Validate(graph,graph.Items.Single(i=>i.Id=="module."+item.Id),store.Read("dogmaEffects",EveBurstJammer.EffectId));
                var p=NativeBurstJammer.Read(item.Id,graph);var prefix="burstJammer."+item.Id+".";
                abilities.Add(new(){Id=item.Id,Mechanism="burstJammer",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",p.CycleUs/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"radius",p.RadiusMeters,"m")},
                    BurstJammer=new(Add(prefix+"radar",p.Settings.Strengths.Radar,"scalar"),Add(prefix+"ladar",p.Settings.Strengths.Ladar,"scalar"),
                        Add(prefix+"magnetometric",p.Settings.Strengths.Magnetometric,"scalar"),Add(prefix+"gravimetric",p.Settings.Strengths.Gravimetric,"scalar"),Add(prefix+"noFalloff",0,"m"))});
            }
            foreach(var (id,ecm) in analysis.Ecm.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var prefix="ecm."+id+".";var cycle=Add(prefix+"cycle",ecm.CycleSeconds,"s");
                abilities.Add(new(){Id=id,Mechanism="effect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=cycle,["capacitorCost"]=Add(prefix+"cost",ecm.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"optimal",ecm.OptimalMeters,"m")},
                    Effects=[new(){Id="ecm",Channel=EffectChannel.Ecm,DurationRef=cycle,ChanceRef=Add(prefix+"chance",1,"scalar"),
                        Ecm=new(Add(prefix+"radar",ecm.Strengths.Radar,"scalar"),Add(prefix+"ladar",ecm.Strengths.Ladar,"scalar"),Add(prefix+"magnetometric",ecm.Strengths.Magnetometric,"scalar"),Add(prefix+"gravimetric",ecm.Strengths.Gravimetric,"scalar"),Add(prefix+"falloff",ecm.FalloffMeters,"m"))}]});
            }
            foreach(var id in trackingIds.Order(StringComparer.Ordinal)){
                var item=activeFit.Items.Single(i=>i.Id==id);var graph=calculator.Compile(activeFit).ExportGraph().Graph;
                EveRemoteTracking.Validate(graph,graph.Items.Single(i=>i.Id=="module."+id),store.Read("dogmaEffects",EveRemoteTracking.EffectId));
                var projection=EveScriptGraph.ProjectNative(graph,item,EveRemoteTracking.EffectId);
                var prefix="remoteTracking."+id+".";var cycle=Add(prefix+"cycle",projection.CycleSeconds,"s");
                abilities.Add(new(){Id=id,Mechanism="effect",Ammo=0,AmmoPerActivation=0,EffectFalloffRef=Add(prefix+"falloff",projection.FalloffMeters,"m"),
                    Stats=new(){["cycle"]=cycle,["capacitorCost"]=Add(prefix+"cost",projection.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"optimal",projection.OptimalMeters,"m")},
                    Effects=projection.Strengths.Where(p=>p.Value!=0).Select(p=>new EffectDefinition{Id=p.Key.ToString(),Channel=p.Key,RemoteTrackingBoost=true,DurationRef=cycle,MaintainRange=true,StackingGroup="default",
                        ChanceRef=Add(prefix+p.Key+".chance",1,"scalar"),PercentRef=Add(prefix+p.Key+".strength",p.Value,"scalar")}).ToList()});
            }
            foreach(var (id,boost) in analysis.SensorBoosts.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var prefix="sensorBoost."+id+".";var cycle=Add(prefix+"cycle",boost.CycleSeconds,"s");
                abilities.Add(new(){Id=id,Mechanism="effect",Ammo=0,AmmoPerActivation=0,EffectFalloffRef=Add(prefix+"falloff",boost.FalloffMeters,"m"),
                    Stats=new(){["cycle"]=cycle,["capacitorCost"]=Add(prefix+"cost",boost.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"optimal",boost.OptimalMeters,"m")},
                    Effects=boost.Strengths.Where(p=>p.Value!=0).Select(p=>new EffectDefinition{Id=p.Key.ToString(),Channel=p.Key,RemoteSensorBoost=true,DurationRef=cycle,MaintainRange=true,StackingGroup="default",
                        ChanceRef=Add(prefix+p.Key+".chance",1,"scalar"),PercentRef=Add(prefix+p.Key+".strength",p.Value,"scalar")}).ToList()});
            }
            foreach(var (id,energy) in analysis.Energy.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var cost=analysis.Capacitor.Consumers.Single(c=>c.InstanceId==id);
                if(cost.CapacitorPerCycle!=energy.CapacitorPerCycle||cost.CycleSeconds!=energy.CycleSeconds)
                    throw new EngineException("EVE_BATTLE_ENERGY_INPUT","Energy and activation resource projections differ.");
                var prefix="energy."+id+".";
                abilities.Add(new(){Id=id,Mechanism="energy",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",energy.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",energy.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"optimal",energy.OptimalMeters,"m")},
                    Energy=new(energy.Operation,energy.Condition,Add(prefix+"amount",energy.AmountGj,"gj"),Add(prefix+"falloff",energy.FalloffMeters,"m"))});
            }
            foreach(var (id,disruption) in analysis.Disruption.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var prefix="disruption."+id+".";var cycle=Add(prefix+"cycle",disruption.CycleSeconds,"s");
                abilities.Add(new(){Id=id,Mechanism="effect",Ammo=0,AmmoPerActivation=0,EffectFalloffRef=Add(prefix+"falloff",disruption.FalloffMeters,"m"),
                    Stats=new(){["cycle"]=cycle,["capacitorCost"]=Add(prefix+"cost",disruption.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"optimal",disruption.OptimalMeters,"m")},
                    Effects=disruption.Strengths.Where(p=>disruption.EffectId!=6422||p.Value!=0).Select(p=>new EffectDefinition{Id=p.Key.ToString(),Channel=p.Key,SensorDampening=disruption.EffectId==6422,DurationRef=cycle,MaintainRange=true,StackingGroup="default",
                        ChanceRef=Add(prefix+p.Key+".chance",1,"scalar"),PercentRef=Add(prefix+p.Key+".strength",p.Value,"scalar")}).ToList()});
            }
            foreach(var (id,tackle) in analysis.WarpDisruption.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                if(!tackle.RuntimeSupported)throw new EngineException("EVE_WARP_ZERO_RUNTIME_UNSUPPORTED","Zero-strength disruptor is valid static source data; zero-strength maintained runtime payloads are not admitted.");
                var prefix="warp."+id+".";var cycle=Add(prefix+"cycle",tackle.CycleSeconds,"s");
                abilities.Add(new(){Id=id,Mechanism="effect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=cycle,["capacitorCost"]=Add(prefix+"cost",tackle.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"range",tackle.OptimalMeters,"m")},
                    Effects=[new(){Id="warp",Channel=EffectChannel.WarpScrambleStatus,DurationRef=cycle,ChanceRef=Add(prefix+"chance",1,"scalar"),MaintainRange=true,
                        Scrambler=tackle.EffectId==5934?WarpScrambler.Payload(tackle.ActivationBlockStrength!.Value,tackle.TargetVelocityMultiplier!.Value):null,
                        WarpStrengthRef=Add(prefix+"strength",tackle.Strength,"scalar")}]});
            }
            foreach(var (id,ewar) in analysis.Ewar.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                EveEwar.RequireTargetPolicy(ewar);
                var channel=ewar.Kind is "webifier" or "stasisGrappler"?EffectChannel.MaxSpeed:EffectChannel.SignatureRadius;
                var activation=analysis.Capacitor.Consumers.Single(c=>c.InstanceId==id);
                if(activation.CapacitorPerCycle!=ewar.CapacitorPerCycle||activation.CycleSeconds!=ewar.CycleSeconds)
                    throw new EngineException("EVE_BATTLE_EWAR_INPUT","EWAR effect and activation resource projections differ.");
                var prefix="ewar."+id+".";var cycle=Add(prefix+"cycle",ewar.CycleSeconds,"s");
                abilities.Add(new(){Id=id,Mechanism="effect",Ammo=0,AmmoPerActivation=0,EffectFalloffRef=Add(prefix+"falloff",ewar.FalloffMeters,"m"),
                    Stats=new(){["cycle"]=cycle,["capacitorCost"]=Add(prefix+"cost",ewar.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"optimal",ewar.OptimalMeters,"m")},
                    Effects=[new(){Id="ewar",Channel=channel,DurationRef=cycle,ChanceRef=Add(prefix+"chance",1,"scalar"),PercentRef=Add(prefix+"strength",ewar.StrengthPercent,"scalar"),
                        MaintainRange=true,StackingGroup=channel==EffectChannel.MaxSpeed?"webifier":"signature"}]});
            }
            var propulsion=new Dictionary<string,EvePropulsionInput>();
            var hardeners=new Dictionary<string,EveHardenerInput>();
            var reactiveArmor=reactiveItems.ToDictionary(i=>i.Id,i=>NativeReactiveArmor.Compile(store,activeFit,i.Id),StringComparer.Ordinal);
            var localSensors=new Dictionary<string,EveLocalSensorBoostInput>();
            var computers=new Dictionary<string,EveWeaponComputerInput>();
            var emergencyHulls=emergencyItems.ToDictionary(i=>i.Id,i=>NativeEmergencyHull.Compile(store,activeFit,i.Id,participant.EmergencyHullPolicy!),StringComparer.Ordinal);
            var breachControls=breachControlItems.ToDictionary(i=>i.Id,i=>NativeBreachControl.Compile(store,activeFit,i.Id,participant.BreachControlPolicy!),StringComparer.Ordinal);
            var phenomena=phenomenaItems.ToDictionary(i=>i.Id,i=>NativePhenomena.Compile(store,activeFit,i.Id,participant.PhenomenaPolicy!),StringComparer.Ordinal);
            var burstProjectors=burstProjectorItems.ToDictionary(i=>i.Id,i=>NativeBurstProjector.Compile(store,activeFit,i.Id,participant.BurstProjectorPolicy!),StringComparer.Ordinal);
            foreach(var (id,binding) in burstProjectors.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var p=binding.Parameters;var prefix="burstProjector."+id+".";
                abilities.Add(new(){Id=id,Mechanism="burstProjector",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",p.CycleUs/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"range",p.RangeMeters,"m")},Effects=[]});
            }
            foreach(var (id,binding) in phenomena.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var p=binding.Parameters;var prefix="phenomena."+id+".";
                abilities.Add(new(){Id=id,Mechanism="phenomena",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",p.CycleUs/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",p.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"range",p.RangeMeters,"m")},
                    Effects=p.Effects.Select(e=>new EffectDefinition{Id=e.RuleId,Channel=e.Channel,CommandBurst=e.CommandBurst,
                        DurationRef=Add(prefix+e.RuleId+".duration",e.DurationUs/1e6,"s"),ChanceRef=Add(prefix+e.RuleId+".chance",1,"scalar"),PercentRef=Add(prefix+e.RuleId+".percent",e.Percent,"scalar")}).ToList()});
            }
            foreach(var (id,binding) in emergencyHulls.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var traces=binding.Offline.Before.Attributes;var prefix="emergencyHull."+id+".";
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",traces["module."+id+"/73"].Value/1000,"s"),["capacitorCost"]=Add(prefix+"cost",traces["module."+id+"/6"].Value,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=NativeEmergencyHull.Channels.Select(c=>new EffectDefinition{Id=c.Channel.ToString(),Channel=c.Channel,DurationMode="paid_cycle",StackingGroup="default",
                        ChanceRef=Add(prefix+c.Channel+".chance",1,"scalar"),PercentRef=Add(prefix+c.Channel+".percent",(traces["module."+id+"/"+c.Attribute].Value-1)*100,"scalar")}).ToList()});
            }
            foreach(var (id,binding) in breachControls.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var traces=binding.Offline.Before.Attributes;var prefix="breachControl."+id+".";
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",traces["module."+id+"/73"].Value/1000,"s"),["capacitorCost"]=Add(prefix+"cost",traces["module."+id+"/6"].Value,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=[new(){Id="breacherReceived",Channel=EffectChannel.BreacherReceived,DurationMode="paid_cycle",StackingGroup="default",
                        ChanceRef=Add(prefix+"chance",1,"scalar"),PercentRef=Add(prefix+"percent",traces["module."+id+"/6257"].Value,"scalar")} ]});
            }
            foreach(var id in computerIds.Order(StringComparer.Ordinal)){
                var item=activeFit.Items.Single(i=>i.Id==id);var activated=calculator.Analyze(activeFit with{Items=activeFit.Items.Select(i=>i.Id==id?i with{Active=true}:i).ToList()});
                var computer=EveWeaponComputer.Compile(store,item,analysis,activated,calculator.Compile(activeFit).ExportGraph().Graph);computers.Add(id,computer);var prefix="computer."+id+".";
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",computer.Activation.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",computer.Activation.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=computer.Bonuses.Select(p=>new EffectDefinition{Id=p.Key.ToString(),Channel=p.Key,LocalWeaponBoost=true,DurationMode="paid_cycle",StackingGroup="default",
                        ChanceRef=Add(prefix+p.Key+".chance",1,"scalar"),PercentRef=Add(prefix+p.Key+".percent",p.Value,"scalar")}).ToList()});
            }
            foreach(var id in localSensorIds.Order(StringComparer.Ordinal)){
                var item=activeFit.Items.Single(i=>i.Id==id);var activated=calculator.Analyze(activeFit with{Items=activeFit.Items.Select(i=>i.Id==id?i with{Active=true}:i).ToList()});
                var local=EveLocalSensorBoost.Compile(item,analysis,activated);localSensors.Add(id,local);var prefix="localSensor."+id+".";
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",local.Activation.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",local.Activation.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=local.Bonuses.Where(p=>p.Value!=0).Select(p=>new EffectDefinition{Id=p.Key.ToString(),Channel=p.Key,LocalSensorBoost=true,DurationMode="paid_cycle",StackingGroup="default",
                        ChanceRef=Add(prefix+p.Key+".chance",1,"scalar"),PercentRef=Add(prefix+p.Key+".percent",p.Value,"scalar")}).ToList()});
            }
            foreach(var id in hardenerIds.Order(StringComparer.Ordinal)){
                var item=activeFit.Items.Single(i=>i.Id==id);var activated=calculator.Analyze(activeFit with{Items=activeFit.Items.Select(i=>i.Id==id?i with{Active=true}:i).ToList()});
                var inputHardener=EveHardenerAdapter.Compile(store,item,analysis,activated);hardeners.Add(id,inputHardener);
                var prefix="hardener."+id+".";
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",inputHardener.Activation.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",inputHardener.Activation.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=inputHardener.Bonuses.Select(b=>new EffectDefinition{Id=b.Key.ToString(),Channel=b.Key,DurationMode="paid_cycle",StackingGroup="default",
                        ChanceRef=Add(prefix+b.Key+".chance",1,"scalar"),PercentRef=Add(prefix+b.Key+".percent",b.Value,"scalar")}).ToList()});
            }
            foreach(var (id,reactiveInput) in reactiveArmor.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var prefix="reactiveArmor."+id+".";
                abilities.Add(new(){Id=id,Mechanism="reactiveArmor",ReactiveArmor=reactiveInput,Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",reactiveInput.CycleUs/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",reactiveInput.CapacitorCostGJ,"gj"),["range"]=Add(prefix+"range",0,"m")}});
            }
            foreach(var id in propulsionIds.Order(StringComparer.Ordinal)){
                var activated=calculator.Analyze(activeFit with{Items=activeFit.Items.Select(i=>i.Id==id?i with{Active=true}:i).ToList()});
                var p=EvePropulsionAdapter.Compile(store,id,analysis,activated);propulsion.Add(id,p);
                var prefix="propulsion."+id+".";var settings=p.Settings;
                abilities.Add(new(){Id=id,Mechanism="selfEffect",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",p.Activation.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",p.Activation.CapacitorPerCycle,"gj"),["range"]=Add(prefix+"range",0,"m")},
                    Effects=[new(){Id="propulsion",Channel=EffectChannel.Propulsion,DurationMode="paid_cycle",ChanceRef=Add(prefix+"chance",1,"scalar"),
                        Propulsion=new(settings.Kind,Add(prefix+"mass",settings.MassAdditionKilograms,"kg"),Add(prefix+"thrust",settings.Thrust,"scalar"),Add(prefix+"boost",settings.SpeedBonusPercent,"scalar"),
                            settings.Kind=="microwarpdrive"?Add(prefix+"signature",settings.SignatureBonusPercent,"scalar"):null)}]});
            }
            foreach(var (id,repair) in analysis.Repairs.OrderBy(p=>p.Key,StringComparer.Ordinal)){
                var cost=analysis.Capacitor.Consumers.Single(c=>c.InstanceId==id);
                if(cost.CapacitorPerCycle!=repair.CapacitorPerCycle||cost.CycleSeconds!=repair.CycleSeconds)
                    throw new EngineException("EVE_BATTLE_REPAIR_INPUT","Repair and activation resource projections differ.");
                var prefix="repair."+id+".";
                var ancillary=ancillaryRepairs.GetValueOrDefault(id);var supply=ancillary is null?null:participant.Supplies[id];
                if(ancillary is not null)ReloadSystem.ValidateDefinition(new(ancillary.MagazineCapacity,ancillary.ReloadUs,supply!.AutomaticReload),supply.Loaded,0);
                abilities.Add(new(){Id=id,Mechanism="repair",MutadaptiveRepair=mutadaptiveRepairs.GetValueOrDefault(id),AncillaryRepair=ancillary,Ammo=supply?.Loaded??0,AmmoPerActivation=ancillary?.ChargesPerCycle??0,
                    Reload=ancillary is null?null:new(ancillary.MagazineCapacity,0,Add(prefix+"reload",ancillary.ReloadUs/1e6,"s"),supply!.AutomaticReload,EveAmmoCargo.PoolKey(ancillary.ChargeTypeId)),
                    Stats=new(){["cycle"]=Add(prefix+"cycle",repair.CycleSeconds,"s"),["capacitorCost"]=Add(prefix+"cost",repair.CapacitorPerCycle,"gj"),
                        ["range"]=Add(prefix+"optimal",repair.RemoteRange?.OptimalMeters??0,"m")},
                    Repair=new(repair.Payload.Layer,repair.Payload.Targeting,repair.Payload.Timing,Add(prefix+"amount",repair.Payload.Amount,"hp"),ancillary?.EffectId==5275?"completion":repair.Payload.AmountSampling,
                        repair.RemoteRange is null?null:Add(prefix+"falloff",repair.RemoteRange.FalloffMeters,"m"))});
            }
            var defense=LayeredDamage.FromFit(analysis,LayeredDamage.RuleVersion);
            defense=defense with{Layers=defense.Layers.Select((layer,index)=>layer with{Hitpoints=layer.Capacity*fractions[index]}).ToList()};
            var recharge=ResourceSystem.FromFit(analysis);var motion=analysis.Motion;
            var receiver=analysis.EwarReceiver??throw new EngineException("EVE_BATTLE_EWAR_INPUT","Target resistance and immunity inputs required.");
            var activationCosts=analysis.Capacitor.Consumers.Concat(analysis.InterdictionEmitters.Values.Select(e=>e.Consumer)).Concat(analysis.Nullifiers.Values.Select(n=>n.Consumer)).Concat(analysis.WarpStabilizers.Values.Select(s=>s.Consumer)).Concat(propulsion.Values.Select(p=>p.Activation)).Concat(hardeners.Values.Select(h=>h.Activation)).Concat(localSensors.Values.Select(s=>s.Activation)).Concat(computers.Values.Select(c=>c.Activation)).ToDictionary(c=>c.InstanceId,c=>{
                var metadata=store.Read("dogmaEffects",c.EffectId);
                if(!metadata.TryGetProperty("dischargeAttributeID",out var attribute)||!attribute.TryGetInt32(out var id)||id<=0)
                    throw new EngineException("EVE_BATTLE_ACTIVATION_COST","Explicit discharge metadata required: "+c.InstanceId);
                return new NativeActivationCost(c.EffectId,id);
            });
            if(transport is {} transportCost)activationCosts.Add(transportCost.Input.ModuleId,new(transportCost.Input.EffectId,6));
            if(beam is {} beamCost)activationCosts.Add(beamCost.ModuleId,new(beamCost.Input?.EffectId??beamCost.ConeInput?.EffectId??beamCost.DisruptiveInput!.EffectId,6));
            if(doomsday is {} costBinding)activationCosts.Add(costBinding.Input.ModuleId,new(costBinding.Input.EffectId,6));
            foreach(var (id,burst) in burstInputs)activationCosts.Add(id,new(burst.EffectId,6));
            foreach(var item in jammerItems)activationCosts.Add(item.Id,new(EveBurstJammer.EffectId,6));
            foreach(var item in emergencyItems)activationCosts.Add(item.Id,new(EveEmergencyHullEnergizer.EffectId,6));
            foreach(var item in breachControlItems)activationCosts.Add(item.Id,new(EveBreachControl.EffectId,6));
            foreach(var item in breacherItems)activationCosts.Add(item.Id,new(101,6));
            foreach(var item in defenderItems)activationCosts.Add(item.Id,new(101,6));
            foreach(var item in phenomenaItems)activationCosts.Add(item.Id,new(NativePhenomena.EffectId,6));
            foreach(var (id,binding) in burstProjectors)activationCosts.Add(id,new(binding.EffectId,6));
            foreach(var item in reactiveItems)activationCosts.Add(item.Id,new(EveReactiveArmor.EffectId,6));
            foreach(var id in analysis.CapacitorInjectors.Keys)activationCosts.Add(id,new(48,null));
            foreach(var (id,j) in shipJumps)activationCosts.Add(id,new(j.EffectId,6));
            foreach(var (id,f) in focusedInputs)activationCosts.Add(id,new(f.TargetEffectId,6));
            var modes=participant.TacticalModePolicy is null?null:EveTacticalModeGraph.Compile(store,activeFit);
            var cloakBinding=NativeCloaking.Compile(store,activeFit,participant.CloakingPolicy);
            var cycleModes=EveCycleModeAdmission.Compile(store,activeFit,participant.CycleModeExperiments,participant.DroneExperiment?.DefenseCapacityPolicy,
                activeFit.Fighters.Count==0?null:EveFighterBattle.ResolvePolicies(activeFit,participant.FighterExperiment,participant.FighterExperiments));
            foreach(var (id,mode) in cycleModes.Bastions){
                var settings=BastionCycle.Configure(mode,new(BastionCycle.Policy,participant.CycleModeExperiments[id].UnknownCapacitorCostGJ!.Value));
                var prefix="cycleMode."+id+".";
                abilities.Add(new(){Id=id,Mechanism="bastion",Ammo=0,AmmoPerActivation=0,Bastion=settings,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",settings.DurationUs/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",settings.ActivationCostGJ,"gj"),["range"]=Add(prefix+"range",0,"m")}});
            }
            foreach(var (id,mode) in cycleModes.CycleModes){
                var settings=new CycleModeSettings(new(mode.DurationUs,!mode.DisallowAutoRepeat),new(mode.CapacitorCostGJ,mode.FuelTypeId,mode.FuelQuantity,ModeResources.ExactFuel)){DroneDefenseCapacityPolicy=participant.DroneExperiment?.DefenseCapacityPolicy};
                var prefix="cycleMode."+id+".";
                abilities.Add(new(){Id=id,Mechanism="cycleMode",Ammo=0,AmmoPerActivation=0,CycleMode=settings,
                    Stats=new(){["cycle"]=Add(prefix+"cycle",mode.DurationUs/1e6,"s"),["capacitorCost"]=Add(prefix+"cost",mode.CapacitorCostGJ.Value!.Value,"gj"),["range"]=Add(prefix+"range",0,"m")}});
            }
            if(participant.CycleModeFuel is null||participant.CycleModeFuel.Keys.Any(k=>!cycleModes.CycleModes.Values.Any(m=>m.FuelTypeId==k)))
                throw new EngineException("CYCLE_MODE_FUEL_INPUT","Fuel pools must belong to registered native fuel modes; no unrelated stock is admitted.");
            var ship=new ShipDefinition{TransportDoomsday=transport,BeamDoomsday=beam,Doomsday=doomsday,ModeFuel=new(participant.CycleModeFuel),FittingGraph=new(calculator.Compile(activeFit).ExportGraph(),propulsion.ToDictionary(p=>p.Key,p=>p.Value.Settings)){ReactiveArmorPolicy=participant.ReactiveArmorPolicy,ReactiveArmor=reactiveArmor,MutadaptiveRepairPolicy=participant.MutadaptiveRepairPolicy,MutadaptiveRepairs=mutadaptiveRepairs,AncillaryRepairPolicy=participant.AncillaryRepairPolicy,AncillaryRepairs=ancillaryRepairs,AutoTargetingPolicy=participant.AutoTargetingPolicy,BreacherPods=breacherPods,BreacherPolicy=participant.BreacherPodPolicy,Defenders=defenders,DefenderExperiment=participant.DefenderExperiment,BreachControl=breachControls,Phenomena=phenomena,BurstProjectors=burstProjectors,BurstProjectorPolicy=participant.BurstProjectorPolicy,EmergencyHull=emergencyHulls,BurstJammerPolicy=participant.BurstJammerPolicy,CommandBursts=burstInputs,FocusedInterdiction=focusedInputs,Bastions=cycleModes.Bastions,CycleModes=cycleModes.CycleModes,ShipJumps=shipJumps,Cloaking=cloakBinding,ActivationCosts=activationCosts,AmmoCargo=cargo,TacticalModes=modes,EntropicPolicy=participant.EntropicPolicy,SmartbombPolicy=participant.SmartbombPolicy,VortonPolicy=participant.VortonPolicy,Bombs=hasBomb?new(participant.BombPolicy!,analysis.BombLaunchers):null},Id=participant.Id,Team=participant.Team,Position=participant.Position,Velocity=participant.Velocity,Defense=defense,
                Facing=participant.ShipMicroJumpExperiment?.Facing,JumpArrival=participant.JumpArrival,
                Modes=modes is null?[]:modes.Variants.Keys.Order(StringComparer.Ordinal).Select(k=>new ModeDefinition{Id=k}).ToList(),InitialModeId=modes?.InitialMode,
                ModeSwitchCooldownRef=modes is null?null:Add("modeCooldown",modes.CooldownUs/1e6,"s"),
                SensorDampeningReceiver=new(receiver.OffensiveModifiersAllowed,analysis.SensorDampeningStrengthMultiplier!.Value),
                SensorStrengths=analysis.SensorStrengths,SensorBoostReceiver=new(receiver.OffensiveModifiersAllowed,analysis.SensorBoostStrengthMultiplier!.Value),
                EcmReceiver=new(receiver.OffensiveModifiersAllowed,analysis.EcmStrengthMultiplier!.Value),
                TargetCountLimits=analysis.TargetCountLimits,
                AmmoCargo=cargo is null?[]:cargo.Entries.ToDictionary(e=>e.PoolKey,e=>e.Quantity,StringComparer.Ordinal),
                EffectImmunities=receiver.OffensiveModifiersAllowed?[]:[EffectChannel.MaxSpeed,EffectChannel.SignatureRadius],
                EffectResistanceRefs=new(){[EffectChannel.MaxSpeed]=Add("webResistance",1-receiver.WebStrengthMultiplier,"scalar"),[EffectChannel.SignatureRadius]=Add("painterResistance",1-receiver.PainterStrengthMultiplier,"scalar")},
                CapacitorRef=Add("capacitor",analysis.Capacitor.Recharge.Capacity*participant.CapacitorFraction,"gj"),
                CapacitorRecharge=recharge.CapacitorRecharge,ShieldRecharge=recharge.ShieldRecharge,
                MaxSpeedRef=Add("speed",motion.MaximumSpeedMetersPerSecond,"m/s"),
                PhysicalMotion=new(Add("mass",motion.MassKilograms,"kg"),Add("inertia",motion.InertiaModifier,"scalar")),
                SignatureRadiusRef=Add("signature",analysis.SignatureRadiusMeters.Value,"m"),LockRangeRef=Add("lockRange",lockRange.Value,"m"),
                LockDurationRef=participant.TargetingPolicy is null?Add("lockDuration",participant.LockDurationSeconds!.Value,"s"):null,
                Targeting=participant.TargetingPolicy is null?null:new(participant.TargetingPolicy,Add("scanResolution",analysis.Attributes.TryGetValue("ship/564",out var scan)&&scan.UnitId==102&&scan.Origin!="declared_dogma_default"?scan.Value:throw new EngineException("EVE_TARGETING_INPUT","Explicit native scan resolution in mm required."),"mm")),RemoteAssistance=analysis.RemoteAssistance!,
                EnergyWarfareMultiplier=analysis.EnergyWarfareMultiplier??throw new EngineException("EVE_BATTLE_COVERAGE","Missing capacitor warfare receiver."),Abilities=abilities};
            foreach(var channel in EveDisruption.ReceiverChannels){
                ship.EffectResistanceRefs.Add(channel,Add("weaponResistance."+channel,1-analysis.WeaponDisruptionStrengthMultiplier!.Value,"scalar"));
                if(!receiver.OffensiveModifiersAllowed)ship.EffectImmunities.Add(channel);
            }
            scenario.Attributes.Objects.Add(attrs);if(battery is not null)scenario.Attributes.Objects.Add(Wire.Clone(battery.Attributes));scenario.Ships.Add(ship);
            if(participant.CrystalExchangeExperiment is {} exchange){
                if(exchange.Policy!=CrystalExchangeSchedule.RuleVersion||participant.CrystalExperiment is null)
                    throw new EngineException("EVE_CRYSTAL_EXCHANGE_POLICY","Explicit physical exchange and wear policies required.");
                var stock=EveCrystalBattleInventory.Compile(store,activeFit,participant.CrystalExperiment,exchange.Spares,exchange.Options);
                scenario.Ships[^1]=ship with{FittingGraph=ship.FittingGraph! with{CrystalInventory=stock}};
            }
            bindings.Add(new(participant.Id,Wire.Hash(fit),analysis,battery){ShipJumps=shipJumps,Propulsion=propulsion,Hardeners=hardeners,LocalSensors=localSensors,AmmoCargo=cargo,Defenders=defenders});
        }
        foreach(var participant in request.Participants){
            if(participant.ChargeOptions is null||participant.ChargeOptions.Count>32)
                throw new EngineException("EVE_CHARGE_OPTIONS","At most 32 explicit weapon option lists required.");
            foreach(var (id,types) in participant.ChargeOptions){
                var item=participant.Fit.Items.SingleOrDefault(i=>i.Id==id);
                if(item?.ChargeTypeId is not int initialType||participant.AmmunitionCargo is null||types is null||types.Count is <1 or >15||types.Distinct().Count()!=types.Count
                    ||types.Any(t=>t<=0||!participant.AmmunitionCargo.ContainsKey(t)))
                    throw new EngineException("EVE_CHARGE_OPTIONS","Loaded weapon, distinct bounded charge choices and declared cargo pools required.");
                var options=new Dictionary<string,NativeChargeVariant>(StringComparer.Ordinal);
                var originalShip=scenario.Ships.Single(s=>s.Id==participant.Id);var active=activeFits[participant.Id];
                foreach(var type in types.Append(initialType).Distinct().Order()){
                    var burst=originalShip.FittingGraph!.CommandBursts.ContainsKey(id);
                    var burstPatch=burst?EveCommandBurstChargeGraph.Compile(store,active,id,type):null;
                    var patch=burst?null:EveChargeGraph.Compile(store,active,id,type);
                    if((burstPatch?.ChangedAttributes??patch!.ChangedAttributes).Any(k=>!k.StartsWith("charge."+id+"/",StringComparison.Ordinal)&&!k.StartsWith("module."+id+"/",StringComparison.Ordinal)))
                        throw new EngineException("EVE_CHARGE_OPTIONS_SCOPE","Charge changes another item; broader dynamic fitting support is required.");
                    var alternate=participant with{NaniteRepairExperiment=null,ModuleThermalDamageExperiment=null,ModuleOverloadExperiment=[],WeaponThermalDamageExperiment=null,WeaponOverloadExperiment=[],ChargeOptions=[],ScriptOptions=[],HicModeExchangeExperiments=[],Fit=participant.Fit with{Items=participant.Fit.Items.Select(i=>i.Id==id?i with{ChargeTypeId=type}:i).ToList()},
                        Supplies=participant.Supplies.ToDictionary(p=>p.Key,p=>p.Key==id?p.Value with{Loaded=0}:p.Value)};
                    if(burst)alternate=alternate with{CommandBurstExperiment=NativeCommandBurst.SelectionPolicy(alternate.Fit.Items.Where(i=>i.Online).Select(i=>i.ChargeTypeId??0))};
                    var assembled=Create(store,request with{Participants=[alternate],SpatialTrips=[],Observatories=null,Collection=request.Collection});
                    var template=WorldFactory.Create(assembled.Scenario).Ships.Single(s=>s.Id==participant.Id).Abilities.Single(a=>a.Id==id);
                    options.Add(EveAmmoCargo.PoolKey(type),new(patch,template){CommandBurstInput=burstPatch});
                }
                originalShip.FittingGraph!.ChargeVariants.Add(id,new(EveAmmoCargo.PoolKey(initialType),options){Policy=originalShip.FittingGraph.CommandBursts.ContainsKey(id)?NativeBurstChargeVariants.Policy:NativeChargeRegistries.RuleVersion});
            }
            if(participant.ScriptOptions is null||participant.ScriptOptions.Count>32)throw new EngineException("EVE_SCRIPT_OPTIONS","Bounded script option lists required.");
            if(participant.HicModeExchangeExperiments is null||participant.HicModeExchangeExperiments.Any(p=>p.Value!=NativeHicModeVariants.Policy||!participant.ScriptOptions.ContainsKey(p.Key)
                ||!participant.Fit.Items.Any(i=>i.Id==p.Key&&SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==899)))
                throw new EngineException("HIC_MODE_EXCHANGE_POLICY","HIC mode exchange requires explicit policy and registered script options on each enrolled generator.");
            foreach(var (id,types) in participant.ScriptOptions){
                var item=participant.Fit.Items.SingleOrDefault(i=>i.Id==id);
                if(item is null||participant.AmmunitionCargo is null||types is null||types.Count>14||types.Distinct().Count()!=types.Count||types.Any(t=>t<=0)||participant.ChargeOptions.ContainsKey(id))throw new EngineException("EVE_SCRIPT_OPTIONS","Script module and distinct bounded choices with declared cargo required.");
                var options=new Dictionary<string,NativeScriptVariant>();var originalShip=scenario.Ships.Single(s=>s.Id==participant.Id);
                var focused=originalShip.FittingGraph!.FocusedInterdiction.ContainsKey(id);
                var hicMode=participant.HicModeExchangeExperiments.ContainsKey(id);
                var choices=types.Select(t=>(int?)t).Append(item.ChargeTypeId);if(!focused||hicMode)choices=choices.Append(null);
                foreach(var type in choices.Distinct().Order()){
                    if(type is int loaded&&!participant.AmmunitionCargo.ContainsKey(loaded))throw new EngineException("EVE_SCRIPT_OPTIONS","Every script choice, including the initially loaded script, requires a cargo pool.");
                    var patch=focused||hicMode?null:EveScriptGraph.Compile(store,activeFits[participant.Id],id,type);
                    var focusedPatch=focused&&!hicMode?EveFocusedScriptGraph.Compile(store,activeFits[participant.Id],id,type!.Value,EveFocusedInterdictionInputs.PaymentPolicy):null;
                    var hicPatch=hicMode?EveHicModeGraph.Compile(store,activeFits[participant.Id],id,type,EveFocusedInterdictionInputs.PaymentPolicy):null;
                    var alternate=participant with{NaniteRepairExperiment=null,ModuleThermalDamageExperiment=null,ModuleOverloadExperiment=[],WeaponThermalDamageExperiment=null,WeaponOverloadExperiment=[],ChargeOptions=[],ScriptOptions=[],HicModeExchangeExperiments=[],Fit=participant.Fit with{Items=participant.Fit.Items.Select(i=>i.Id==id?i with{ChargeTypeId=type}:i).ToList()}};
                    if(hicMode){
                        var targeted=new Dictionary<string,string>(participant.FocusedInterdictionExperiments,StringComparer.Ordinal);var sphere=new Dictionary<string,string>(participant.InterdictionEmitterExperiments,StringComparer.Ordinal);
                        targeted.Remove(id);sphere.Remove(id);if(type is null)sphere[id]="nullsec_paid_cycle";else targeted[id]=NativeFocusedInterdiction.Policy;
                        alternate=alternate with{FocusedInterdictionExperiments=targeted,InterdictionEmitterExperiments=sphere};
                    }
                    var assembled=Create(store,request with{Participants=[alternate],SpatialTrips=[],Observatories=null,Collection=request.Collection});var template=WorldFactory.Create(assembled.Scenario).Ships.Single(s=>s.Id==participant.Id).Abilities.Single(a=>a.Id==id);
                    options.Add(NativeScriptRegistries.Key(type),new(patch,template){FocusedInput=focusedPatch,HicModeInput=hicPatch});
                }
                originalShip.FittingGraph!.ScriptVariants.Add(id,new(NativeScriptRegistries.Key(item.ChargeTypeId),options){Policy=hicMode?NativeHicModeVariants.Policy:focused?NativeFocusedScriptVariants.Policy:NativeScriptRegistries.RuleVersion});
            }
        }
        foreach(var participant in request.Participants){
            if(participant.WeaponOverloadExperiment is null||participant.WeaponOverloadExperiment.Count>32||participant.WeaponOverloadExperiment.Distinct().Count()!=participant.WeaponOverloadExperiment.Count)throw new EngineException("EVE_WEAPON_HEAT_INPUT","Bounded unique experimental weapon overload list required.");
            var enrolled=participant.WeaponOverloadExperiment.Concat(participant.ModuleOverloadExperiment??throw new EngineException("EVE_MODULE_HEAT_INPUT","Explicit module overload list required.")).ToArray();
            if(enrolled.Length>32||enrolled.Distinct().Count()!=enrolled.Length||participant.WeaponThermalDamageExperiment is not null&&participant.ModuleThermalDamageExperiment is not null)throw new EngineException("EVE_MODULE_HEAT_INPUT","Unique bounded module enrollment and one thermal damage plan required.");
            var damagePlan=participant.ModuleThermalDamageExperiment??participant.WeaponThermalDamageExperiment;
            if(enrolled.Length==0){if(damagePlan is not null)throw new EngineException("THERMAL_DAMAGE_INPUT","Thermal damage requires declared heated modules.");continue;}
            var index=scenario.Ships.FindIndex(s=>s.Id==participant.Id);var ship=scenario.Ships[index];var native=ship.FittingGraph!;var fit=activeFits[participant.Id];
            var heat=EveHeat.Compile(store,fit);var variants=new Dictionary<string,Dictionary<string,EveOverloadGraphInput>>(StringComparer.Ordinal);
            foreach(var id in enrolled){
                var item=fit.Items.SingleOrDefault(i=>i.Id==id);var analysis=bindings.Single(b=>b.ShipId==participant.Id).ActiveFit;
                if(item is null||participant.WeaponOverloadExperiment.Contains(id)&&(!analysis.Weapons.ContainsKey(id)||item.ChargeTypeId is null)||!analysis.Weapons.ContainsKey(id)&&!analysis.Smartbombs.ContainsKey(id)&&!analysis.Energy.ContainsKey(id)&&!analysis.Repairs.ContainsKey(id)&&!native.Propulsion.ContainsKey(id)&&!NativeModuleEffects.Manages(native,id))throw new EngineException("EVE_WEAPON_HEAT_INPUT","Admitted conventional weapon, repair, capacitor, propulsion, targeted EWAR or admitted intrinsic local module required.");
                var choices=native.CrystalInventory?.Variants.TryGetValue(id,out var crystalVariants)==true?crystalVariants.Keys.Select(t=>(int?)t):native.ChargeVariants.TryGetValue(id,out var registry)?registry.Variants.Values.Select(v=>(int?)v.ChargeTypeId):native.ScriptVariants.TryGetValue(id,out var scripts)?scripts.Variants.Values.Select(v=>v.ScriptTypeId):new[]{item.ChargeTypeId};
                variants.Add(id,choices.ToDictionary(WeaponOverload.VariantKey,type=>EveOverloadGraph.Compile(store,fit with{Items=fit.Items.Select(i=>i.Id==id?i with{ChargeTypeId=type}:i).ToList()},id,true),StringComparer.Ordinal));
            }
            ThermalDamageBinding? damage=null;
            if(damagePlan is {} plan){
                var offlines=new Dictionary<string,Dictionary<string,EveOnlineGraphInput>>(StringComparer.Ordinal);
                foreach(var slot in heat.Racks.Where(r=>r.Slots.Any(s=>s.Module is {} m&&variants.ContainsKey(m.Id))).SelectMany(r=>r.Slots).Where(s=>s.Module?.Online==true)){
                    var id=slot.Module!.Id;var item=fit.Items.Single(i=>i.Id==id);
                    var choices=native.CrystalInventory?.Variants.TryGetValue(id,out var crystalVariants)==true?crystalVariants.Keys.Select(t=>(int?)t):native.ChargeVariants.TryGetValue(id,out var registry)?registry.Variants.Values.Select(v=>(int?)v.ChargeTypeId):native.ScriptVariants.TryGetValue(id,out var scripts)?scripts.Variants.Values.Select(v=>v.ScriptTypeId):new[]{item.ChargeTypeId};
                    offlines.Add(id,choices.ToDictionary(type=>type is int t?EveAmmoCargo.PoolKey(t):"none",type=>EveOnlineGraph.Compile(store,fit with{Items=fit.Items.Select(i=>i.Id==id?i with{ChargeTypeId=type}:i).ToList()},id,false),StringComparer.Ordinal));
                }
                damage=new(Wire.Clone(plan),offlines);
            }
            scenario.Ships[index]=ship with{FittingGraph=native with{WeaponHeat=new(heat,variants){ThermalDamage=damage}}};
        }
        foreach(var participant in request.Participants.Where(p=>p.Fit.Drones.Count!=0))EveDroneBattle.Add(store,scenario,participant.Id,activeFits[participant.Id],participant.DroneExperiment!);
        foreach(var participant in request.Participants.Where(p=>p.Fit.Fighters.Count!=0))EveFighterBattle.Add(store,scenario,participant.Id,activeFits[participant.Id],participant.FighterExperiment,participant.FighterExperiments);
        EveObservatoryBattle.Add(store,request,scenario);
        EveHackingModules.Add(store,request,scenario);EveMiningModules.Add(store,request,scenario);EveSalvageModules.Add(store,request,scenario);
        EveCollectionCargo.Add(store,request,scenario);
        EveCollectionStorage.Add(request,scenario);
        foreach(var participant in request.Participants.Where(p=>p.NaniteRepairExperiment is not null)){
            var index=scenario.Ships.FindIndex(s=>s.Id==participant.Id);
            scenario.Ships[index]=scenario.Ships[index] with{NaniteRepair=new(EveNaniteRepair.Compile(store,activeFits[participant.Id]),Wire.Clone(participant.NaniteRepairExperiment!))};
        }
        EveBattleFuel.Add(store,request,scenario);
        _=WorldFactory.Create(scenario);
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion),request,scenario,bindings);
    }
    public static void Verify(SdeStore store,EveBattleAssembly assembly)
    {
        var expected=Create(store,assembly.Request);
        if(Wire.Hash(expected)!=Wire.Hash(assembly))throw new EngineException("EVE_BATTLE_BINDING","Assembly differs from the pinned source and retained request.");
    }
}
