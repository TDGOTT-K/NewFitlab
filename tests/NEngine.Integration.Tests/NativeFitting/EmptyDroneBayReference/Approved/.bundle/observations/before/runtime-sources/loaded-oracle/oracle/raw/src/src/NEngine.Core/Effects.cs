using System.Buffers.Binary;
using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<EffectChannel>))]
public enum EffectChannel { Ecm, MaxSpeed, LockRange, LockDuration,
    ShieldEm,ShieldExplosive,ShieldKinetic,ShieldThermal,ArmorEm,ArmorExplosive,ArmorKinetic,ArmorThermal,HullEm,HullExplosive,HullKinetic,HullThermal,SignatureRadius,
    TurretTracking,TurretOptimal,TurretFalloff,MissileExplosionRadius,MissileExplosionVelocity,MissileFlightSpeed,MissileFlightTime,Mass,InertiaModifier,Propulsion,MwdInhibit,
    ShieldRepairAmount,ArmorRepairAmount,HullRepairAmount,RemoteRepairReceived,RemoteRepairInhibit,TurretDamage,TurretCycle,MissileDamage,MissileCycle,ActivationCost,CapacitorRechargeTime,ShieldRechargeTime,CapacitorCapacity,ShieldCapacity,EnergyWarfareReceived,ScanResolution,RadarStrength,LadarStrength,MagnetometricStrength,GravimetricStrength,WarpScrambleStatus,FighterJumpInhibit,ModuleActivationBlock,WarpStabilization,InterdictionNullification,InterdictionEmission,CommandBurst,BreacherReceived }

/// <summary>Explicit synthetic payload. References bind through the fitting attribute graph.</summary>
public sealed record EffectDefinition
{
    public CommandBurstPayload? CommandBurst { get; init; }
    public bool IntrinsicSourceRestriction { get; init; }
    public bool FighterSupportControl { get; init; }
    public bool FighterInterception { get; init; }
    public FocusedInterdictionPayload? FocusedInterdiction { get; init; }
    public InterdictionEmitterSettings? Emitter { get; init; }
    public int? BubbleImmunity { get; init; }
    public WarpScramblerPayload? Scrambler { get; init; }
    public ModuleActivationBlock? ModuleBlock { get; init; }
    public string? WarpStrengthRef { get; init; }
    public bool LocalWeaponBoost { get; init; }
    public bool LocalSensorBoost { get; init; }
    public EcmDefinition? Ecm { get; init; }
    public bool RemoteSensorBoost { get; init; }
    public bool RemoteTrackingBoost { get; init; }
    public bool SensorDampening { get; init; }
    public PropulsionDefinition? Propulsion { get; init; }
    public required string Id { get; init; }
    public required EffectChannel Channel { get; init; }
    public string? DurationRef { get; init; }
    public string DurationMode { get; init; } = "fixed";
    public required string ChanceRef { get; init; }
    public string? PercentRef { get; init; }
    public string? StackingGroup { get; init; }
    public bool MaintainRange { get; init; }
}
public sealed record EffectPayload(string RuleId, EffectChannel Channel, long DurationUs, double Chance,
    double Percent, string? StackingGroup, bool MaintainRange,string DurationMode="fixed",PropulsionSettings? Propulsion=null,double? FalloffMeters=null)
{
    public CommandBurstPayload? CommandBurst { get; init; }
    public bool IntrinsicSourceRestriction { get; init; }
    public bool FighterSupportControl { get; init; }
    public bool FighterInterception { get; init; }
    public FocusedInterdictionPayload? FocusedInterdiction { get; init; }
    public InterdictionEmitterSettings? Emitter { get; init; }
    public int? BubbleImmunity { get; init; }
    public WarpScramblerPayload? Scrambler { get; init; }
    public ModuleActivationBlock? ModuleBlock { get; init; }
    public int? WarpStrength { get; init; }
    public bool LocalWeaponBoost { get; init; }
    public bool LocalSensorBoost { get; init; }
    public EcmSettings? Ecm { get; init; }
    public bool RemoteSensorBoost { get; init; }
    public bool RemoteTrackingBoost { get; init; }
    public bool SensorDampening { get; init; }
}
public sealed record EffectState
{
    public NativeBurstProjectorEffectOrigin? BurstProjector {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PulsedReceiverEffectOrigin? PulsedReceiver {get;init;}
    public StasisProbeEffectOrigin? StasisProbe {get;init;}
    public CommandBurstPayload? CommandBurst { get; init; }
    public bool FighterSupportControl { get; init; }
    public bool FighterInterception { get; init; }
    public NativeModeReceiverSample? NativeModeReceiver { get; init; }
    public bool RemoteTrackingBoost { get; init; }
    public FocusedInterdictionPayload? FocusedInterdiction { get; init; }
    public InterdictionEmitterSettings? Emitter { get; init; }
    public int? BubbleImmunity { get; init; }
    public WarpScramblerPayload? Scrambler { get; init; }
    public ModuleActivationBlock? ModuleBlock { get; init; }
    public int? WarpStrength { get; init; }
    public double? FalloffMeters { get; init; }
    public PropulsionSettings? Propulsion { get; init; }
    public required string Id { get; init; }
    public required string CauseId { get; init; }
    public required string SourceId { get; init; }
    public required string AbilityId { get; init; }
    public required string TargetId { get; init; }
    public required string RuleId { get; init; }
    public required EffectChannel Channel { get; init; }
    public long StartedAtUs { get; init; }
    public long ActivationOrdinal { get; init; }
    public string? ActivationModeId { get; init; }
    public long ExpiresAtUs { get; set; }
    public long? EndedAtUs { get; set; }
    public double Percent { get; init; }
    public string? StackingGroup { get; init; }
    public double Range { get; init; }
    public bool MaintainRange { get; init; }
    public string Status { get; set; } = "active";
    public string? EndReason { get; set; }
    public string? EndCauseEffectId { get; set; }
    public long? EndEventSequence { get; set; }
    public long? StartEventSequence { get; set; }
}
public record EffectRequest(string SourceId, string AbilityId, string TargetId, string CauseId,
    long ActivationOrdinal, double Range, EffectPayload Payload, string? ModeId = null)
{
    public NativeBurstProjectorEffectOrigin? BurstProjector {get;init;}
    public PulsedReceiverEffectOrigin? PulsedReceiver {get;init;}
    public StasisProbeEffectOrigin? StasisProbe {get;init;}
    public EcmApplication? Ecm { get; init; }
}
public record EffectRoll(string EffectId, double Chance, double Sample, bool Applied, string? Rejection)
{
    public EcmApplication? Ecm { get; init; }
}
public record EffectContribution(string EffectId, string SourceId, string AbilityId, EffectChannel Channel,
    double Percent, long ExpiresAtUs)
{
    public NativeModeReceiverSample? NativeModeReceiver { get; init; }
    public FocusedInterdictionPayload? FocusedInterdiction { get; init; }
    public InterdictionEmitterSettings? Emitter { get; init; }
    public int? BubbleImmunity { get; init; }
    public WarpScramblerPayload? Scrambler { get; init; }
    public ModuleActivationBlock? ModuleBlock { get; init; }
    public int? WarpStrength { get; init; }
    public RangedEffectApplication? RangeApplication { get; init; }
}
public sealed record LockingCapabilitySnapshot(double LockRange,IReadOnlyList<string> EcmSources,AttributeTrace RangeTrace)
{
    public NEngine.Core.Dogma.DogmaTrace? NativeRangeTrace { get; init; }
}
public sealed record CapabilitySnapshot(double MaxSpeed, double LockRange, double? LockDurationSeconds,
    IReadOnlyList<string> EcmSources, IReadOnlyDictionary<string, AttributeTrace> Attributes,
    IReadOnlyList<EffectContribution> Contributions, double DamageTakenMultiplier,
    IReadOnlyDictionary<string, AbilityCapabilities> Abilities)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CapitalMicroJumpWarpRestriction? MicroJumpWarpRestriction { get; init; }
    public DroneBaySettings? EffectiveDroneBay { get; init; }
    public Dogma.DogmaTrace? NativeDroneControlTrace { get; init; }
    public IReadOnlyDictionary<string,Dogma.DogmaTrace>? NativeDroneTraces { get; init; }
    public IReadOnlyDictionary<string,ModuleActivationStatus> ModuleActivationBlocks { get; init; } = new Dictionary<string,ModuleActivationStatus>();
    public int? WarpStatus { get; init; }
    public int? FighterTackleTypeId { get; init; }
    public IReadOnlyDictionary<string,Dogma.DogmaTrace>? FighterTackleTraces { get; init; }
    public SensorStrengths? SensorStrengths { get; init; }
    public double? ScanResolutionMm { get; init; }
    public double LockDurationMultiplier { get; init; }=1;
    public double EnergyWarfareMultiplier { get; init; }=1;
    public RemoteAssistanceSettings RemoteAssistance { get; init; } = new();
    public IReadOnlyList<FighterActivation> FighterBusy { get; init; } = [];
    public FighterServiceView? FighterService { get; init; }
    public PhysicalMotionParameters? PhysicalMotion { get; init; }
    public double? InertiaSeconds { get; init; }
    public IReadOnlyList<PropulsionProjection> Propulsion { get; init; } = [];
    public IReadOnlyDictionary<string,Dogma.DogmaTrace>? NativeGraphTraces { get; init; }
    public IReadOnlyList<ActionConstraintView> ActionConstraints { get; init; } = [];
    public IReadOnlyDictionary<string,DamageVector> DefenseResonances { get; init; } = new Dictionary<string,DamageVector>();
    public Dogma.DogmaTrace? FighterMissileReceiverTrace { get; init; }
    public Dogma.DogmaTrace? VortonReceiverTrace { get; init; }
    public double? SignatureRadiusMeters { get; init; }
}

/// <summary>Order-independent named random draws; all inputs are included in checkpoints.</summary>
public static class DeterministicRandom
{
    public const string Version = "sha256-canonical-v1";
    public static double EffectSample(ulong seed, string source, string ability, long ordinal, string rule, string target)
    {
        var digest = Convert.FromHexString(Wire.Hash(new { version = Version, seed, source, ability, ordinal, rule, target }));
        return (BinaryPrimitives.ReadUInt64BigEndian(digest) >> 11) / 9007199254740992.0;
    }
}

/// <summary>Owns lifecycle and derived capabilities. Damage, commands and queries consume the same state.</summary>
public static class EffectSystem
{
    private static EffectState[] ActiveEffects(WorldState world,string shipId,bool includeExternalEffects){
        var ship=world.Ships.Single(s=>s.Id==shipId);
        return CommandBursts.LivePropulsion(world,ship,NativeModeRuntime.LiveEffects(world,ship,world.Effects.Where(e=>includeExternalEffects&&e.TargetId==shipId&&e.Status=="active").OrderBy(e=>e.Id,StringComparer.Ordinal)));
    }
    private static string[] EcmSources(IEnumerable<EffectState> effects)=>effects.Where(e=>e.Channel==EffectChannel.Ecm)
        .Select(e=>e.SourceId).Distinct().Order(StringComparer.Ordinal).ToArray();
    private static void AddPercentEffect(AttributeDocument graph,EffectState effect,string attribute,List<string> targets,double percent){
        graph.Objects.Add(new(){Id=effect.Id,Kind="effect"});
        graph.Modifiers.Add(new(){Id=effect.Id,SourceId=effect.Id,Target=new(){Ids=targets},Attribute=attribute,
            Operation="percent",Value=new(){Value=percent},StackingGroup=effect.StackingGroup});
    }
    /// <summary>Current lock dependencies only; uses the same mode compiler and percent evaluator as the full capability query.</summary>
    public static LockingCapabilitySnapshot QueryLocking(WorldState world,string shipId,bool includeExternalEffects=true){
        var ship=world.Ships.Single(s=>s.Id==shipId);var effects=ActiveEffects(world,shipId,includeExternalEffects);
        var native=NativeLockingGraph.Query(world,ship,effects);
        var graph=new AttributeDocument{Id="capabilities",Objects=[new(){Id="target",Kind="ship",Attributes=new(){
            ["lockRange"]=new("m",new(){Value=native is null?ship.BaseLockRange:NativeLockingGraph.Read(native),Unit="m"})}}]};
        ModeSystem.AddModifiers(graph,ship,ModeStat.LockRange);
        foreach(var effect in effects.Where(e=>native is null&&e.Channel==EffectChannel.LockRange))
            AddPercentEffect(graph,effect,"lockRange",["target"],RangedEffects.Sample(world,effect)?.EffectivePercent??effect.Percent);
        var trace=new AttributeEvaluator(graph).Evaluate("target/lockRange");
        if(trace.Final.Value is <0 or >1e9)throw new EngineException("CAPABILITY_RANGE","Effective lock range exceeds the synthetic capability budget.");
        return new(trace.Final.Value,EcmSources(effects),trace){NativeRangeTrace=native};
    }
    public static string? AbilityAttribute(EffectChannel channel)=>channel==EffectChannel.ActivationCost?"capacitorCost":WeaponAttribute(channel)??(RepairSystem.ChannelLayer(channel) is null?null:"repairAmount");
    public static bool AbilityEligible(EffectChannel channel,AbilityState ability)=>channel==EffectChannel.ActivationCost||WeaponEligible(channel,ability)||RepairSystem.Eligible(channel,ability);
    public static string? WeaponAttribute(EffectChannel c)=>c switch {
        EffectChannel.TurretDamage or EffectChannel.MissileDamage=>"damage",EffectChannel.TurretCycle or EffectChannel.MissileCycle=>"cycle",
        EffectChannel.TurretTracking=>"turretTracking",EffectChannel.TurretOptimal=>"range",EffectChannel.TurretFalloff=>"turretFalloff",
        EffectChannel.MissileExplosionRadius=>"explosionRadius",EffectChannel.MissileExplosionVelocity=>"explosionVelocity",
        EffectChannel.MissileFlightSpeed=>"missileSpeed",EffectChannel.MissileFlightTime=>"flightTime",_=>null
    };
    public static bool WeaponEligible(EffectChannel c,AbilityState a)=>c switch {
        EffectChannel.TurretDamage or EffectChannel.TurretCycle=>a.Turret is not null,
        EffectChannel.MissileDamage or EffectChannel.MissileCycle=>a.Mechanism=="missile",
        EffectChannel.TurretTracking or EffectChannel.TurretOptimal or EffectChannel.TurretFalloff=>a.Turret is not null,
        EffectChannel.MissileExplosionRadius or EffectChannel.MissileExplosionVelocity=>a.MissileApplication is not null,
        EffectChannel.MissileFlightSpeed or EffectChannel.MissileFlightTime=>a.Mechanism is "missile" or "breacherPod",_=>false
    };
    public static string? DefenseAttribute(EffectChannel channel)=>channel switch {
        EffectChannel.ShieldEm=>"shieldEm",EffectChannel.ShieldExplosive=>"shieldExplosive",EffectChannel.ShieldKinetic=>"shieldKinetic",EffectChannel.ShieldThermal=>"shieldThermal",
        EffectChannel.ArmorEm=>"armorEm",EffectChannel.ArmorExplosive=>"armorExplosive",EffectChannel.ArmorKinetic=>"armorKinetic",EffectChannel.ArmorThermal=>"armorThermal",
        EffectChannel.HullEm=>"hullEm",EffectChannel.HullExplosive=>"hullExplosive",EffectChannel.HullKinetic=>"hullKinetic",EffectChannel.HullThermal=>"hullThermal",_=>null
    };
    public static EffectRoll Apply(WorldState world, EffectRequest request)
    {
        var target = world.Ships.Single(s => s.Id == request.TargetId);
        var p = request.Payload;
        SourceCycleRestriction.Validate(p);
        if(p.IntrinsicSourceRestriction&&request.SourceId!=request.TargetId)throw new EngineException("SOURCE_RESTRICTION_RECIPIENT","Intrinsic restriction must address its activation source.");
        RangedEffects.Validate(p);
        EcmSystem.ValidatePayload(p);
        LocalSensorBoosting.ValidatePayload(p);LocalWeaponBoosting.ValidatePayload(p);RemoteTrackingBoosting.ValidatePayload(p);
        NativeInterdictionEmitter.ValidatePayload(p);NativeNullifier.ValidatePayload(p);ModuleActivationBlocks.ValidatePayload(p);WarpDisruption.ValidatePayload(p);
        if((p.Ecm is null)!=(request.Ecm is null))throw new EngineException("ECM_PLAN","ECM requires its pre-effect activation sample.");
        if(p.Channel==EffectChannel.Propulsion){
            if(p.Propulsion is null||p.DurationMode!="paid_cycle"||p.Chance!=1||p.Percent!=0||p.StackingGroup is not null||p.MaintainRange)
                throw new EngineException("PROPULSION_DEFINITION","Invalid intrinsic propulsion payload.");
            PropulsionSystem.Validate(p.Propulsion);
        }
        var id = CommandBursts.EffectId(request.CauseId,p.RuleId,request.TargetId,p.CommandBurst is not null||request.StasisProbe is not null||request.BurstProjector is not null);
        var resistance = target.EffectResistances.GetValueOrDefault(p.Channel);
        var chance = request.Ecm?.Chance??p.Chance * (!p.IntrinsicSourceRestriction&&ActionConstraintSystem.Binary(p.Channel) ? 1 - resistance : 1);
        var sample = DeterministicRandom.EffectSample(world.Seed, request.SourceId, request.AbilityId,
            request.ActivationOrdinal, p.RuleId, request.TargetId);
        var rejection = CommandBursts.TargetFailure(world,target,p) is string burstFailure?burstFailure:NativeFighterSupportControl.TargetFailure(target,p) is string supportFailure?supportFailure:NativeFighterInterception.TargetFailure(world,target,p) is string interceptionFailure?interceptionFailure:p.Channel==EffectChannel.InterdictionEmission&&(request.SourceId!=request.TargetId||NativeInterdictionEmitter.TargetFailure(world,target,p) is not null)?"HIC_FIELD_SELF_RECEIVER":p.Channel==EffectChannel.InterdictionNullification&&(request.SourceId!=request.TargetId||NativeNullifier.TargetFailure(world,target) is not null)?"NULLIFIER_SELF_RECEIVER":p.Channel==EffectChannel.WarpStabilization&&request.SourceId!=request.TargetId?"STABILIZER_SELF_ONLY":!DroneSystem.InSpace(target)?"TARGET_UNAVAILABLE":p.LocalWeaponBoost&&request.SourceId!=request.TargetId?"WEAPON_COMPUTER_SELF_ONLY":p.LocalSensorBoost&&request.SourceId!=request.TargetId?"LOCAL_SENSOR_SELF_ONLY":DefenseAttribute(p.Channel) is not null&&target.Defense is null&&target.Fighter is null ? "LAYERED_TARGET_REQUIRED"
            :request.Ecm is {ReceiverAllowed:false}?"IMMUNE"
            :FighterJump.TargetFailure(target,p) is string fighterJumpFailure?fighterJumpFailure
            :ModuleActivationBlocks.TargetFailure(world,target,p) is string moduleFailure?moduleFailure
            :WarpDisruption.TargetFailure(world,target,p) is string warpFailure?warpFailure
            :SensorDampening.Failure(target,p) is string sensorFailure?sensorFailure
            :SensorStrength.Failure(target,p) is string strengthFailure?strengthFailure
            :SensorBoosting.Failure(world,target,p,request.SourceId) is string boostFailure?boostFailure
            :RemoteTrackingBoosting.TargetFailure(world,target,p) is string trackingFailure?trackingFailure
            :p.Channel==EffectChannel.ScanResolution&&target.Targeting is null?"TARGET_SCAN_RESOLUTION_UNAVAILABLE"
            : p.Channel==EffectChannel.Propulsion&&p.Propulsion is not null?PropulsionSystem.TargetFailure(target,p.Propulsion)
                ??(request.SourceId!=request.TargetId?"PROPULSION_SELF_ONLY":world.Effects.Any(e=>e.TargetId==target.Id&&e.Channel==EffectChannel.Propulsion&&e.Status=="active")?"PROPULSION_ACTIVE_LIMIT":null)
            : !p.LocalWeaponBoost&&AbilityAttribute(p.Channel) is not null&&!target.Abilities.Any(a=>AbilityEligible(p.Channel,a)) ? "NO_COMPATIBLE_ABILITIES"
            : RechargeTimingSystem.TargetFailure(target,p.Channel) is string resourceFailure?resourceFailure
            : p.Channel==EffectChannel.SignatureRadius&&target.SignatureRadiusMeters is null ? "TARGET_SIGNATURE_REQUIRED"
            : p.Channel is EffectChannel.Mass or EffectChannel.InertiaModifier&&target.PhysicalMotion is null ? "TARGET_PHYSICAL_MOTION_REQUIRED"
            : !p.IntrinsicSourceRestriction&&!p.LocalSensorBoost&&!p.LocalWeaponBoost&&!p.RemoteTrackingBoost&&target.EffectImmunities.Contains(p.Channel) ? "IMMUNE" : sample >= chance ? "CHANCE_FAILED" : null;
        if (rejection is null)
        {
            var nativeReceiver=NativeModeRuntime.SampleReceiver(world,target,p);
            // Ordinary effects refresh by rule; detached bursts refresh by buff identity across charge slots.
            foreach (var old in world.Effects.Where(e => e.Status == "active" && e.TargetId == request.TargetId
                && (request.StasisProbe is not null?e.StasisProbe is not null:e.StasisProbe is null&&e.SourceId == request.SourceId
                && e.AbilityId == request.AbilityId && (p.CommandBurst is {} burst?e.CommandBurst?.BuffId==burst.BuffId:e.CommandBurst is null&&e.RuleId==p.RuleId))))
                End(old, world.TimeUs, "REFRESHED");
            world.Effects.Add(new() { Id = id, CauseId = request.CauseId, SourceId = request.SourceId,
                BurstProjector=request.BurstProjector,PulsedReceiver=request.PulsedReceiver,StasisProbe=request.StasisProbe,
                AbilityId = request.AbilityId, TargetId = request.TargetId, RuleId = p.RuleId, Channel = p.Channel,
                StartedAtUs = world.TimeUs, ActivationOrdinal = request.ActivationOrdinal, ActivationModeId = request.ModeId,
                ExpiresAtUs = checked(world.TimeUs + p.DurationUs),
                CommandBurst=p.CommandBurst,FighterSupportControl=p.FighterSupportControl,FighterInterception=p.FighterInterception,RemoteTrackingBoost=p.RemoteTrackingBoost,FocusedInterdiction=p.FocusedInterdiction,Emitter=p.Emitter,BubbleImmunity=p.BubbleImmunity,Scrambler=p.Scrambler,ModuleBlock=p.ModuleBlock,WarpStrength=p.WarpStrength,NativeModeReceiver=nativeReceiver,Percent = nativeReceiver?.Percent??LocalSensorBoosting.Percent(target,p), StackingGroup = p.StackingGroup,
                Range = request.Range, MaintainRange = p.MaintainRange,Propulsion=p.Propulsion,FalloffMeters=p.FalloffMeters });
        }
        var roll=new EffectRoll(id, chance, sample, rejection is null, rejection){Ecm=request.Ecm};
        if(request.Ecm is not null&&request.BurstProjector is null)world.EcmAttempts.Add(new(long.Parse(request.CauseId,System.Globalization.CultureInfo.InvariantCulture),request.SourceId,request.AbilityId,request.TargetId,p.RuleId,request.ActivationOrdinal,roll));
        return roll;
    }

    public static void Reconcile(WorldState world,Func<WorldState,string,CapabilitySnapshot>? query=null,IReadOnlySet<string>? pendingRenewals=null)
    {
        foreach (var e in world.Effects.Where(e => e.Status == "active"))
        {
            var source = world.Ships.FirstOrDefault(s => s.Id == e.SourceId);
            var target = world.Ships.FirstOrDefault(s => s.Id == e.TargetId);
            var ability = source?.Abilities.FirstOrDefault(a => a.Id == e.AbilityId);
            var reason = source is null || e.CommandBurst is null&&e.StasisProbe is null&&e.BurstProjector is null&&!DroneSystem.InSpace(source) ? "SOURCE_UNAVAILABLE"
                : e.CommandBurst is null&&e.StasisProbe is null&&e.BurstProjector is null&&ModuleThermal.IsBurned(source,e.AbilityId)?"MODULE_BURNED_OUT"
                : target is null || !DroneSystem.InSpace(target) ? "TARGET_UNAVAILABLE"
                : world.TimeUs >= e.ExpiresAtUs && pendingRenewals?.Contains(e.Id)!=true ? "EXPIRED"
                : e.MaintainRange && (ability is null || !ability.Active) ? "SOURCE_DEACTIVATED"
                : e.MaintainRange && ability!.TargetId != e.TargetId ? "TARGET_CHANGED"
                : e.MaintainRange && (source.Position - target.Position).Length() > (e.FalloffMeters is double falloff?RangedEffects.Maximum(e.Range,falloff):e.Range) ? "OUT_OF_RANGE" : null;
            if (reason is not null) End(e, world.TimeUs, reason);
        }
        ActionConstraintSystem.Reconcile(world);
        SensorBoosting.Reconcile(world);
        foreach (var ship in world.Ships)
        {
            ship.Capabilities = query is null?Query(world,ship.Id):query(world,ship.Id);
            MotionSystem.Reconcile(ship,world.TimeUs);
        }
    }

    public static CapabilitySnapshot Query(WorldState world, string shipId, bool includeExternalEffects = true)
    {
        var ship = world.Ships.Single(s => s.Id == shipId);
        var effects = ActiveEffects(world,shipId,includeExternalEffects);
        var graph = new AttributeDocument { Id = "capabilities" };
        var ranges=effects.ToDictionary(e=>e.Id,e=>RangedEffects.Sample(world,e));
        var native=NativeMotionGraph.Query(world,ship,effects,ranges);
        NativeFighterRuntime.ValidateCurrent(world,ship);
        var fighterDamage=NativeFighterDamage.Query(world,ship);
        var nativeDrone=NativeDroneRuntime.Query(world,ship,effects,ranges);
        var droneBay=NativeDroneRuntime.CarrierBay(world,ship);
        var fighterTackle=FighterTackle.Query(ship,effects);
        var nativeCosts=world.FittingGraphs.TryGetValue(ship.Id,out var nativeBinding)?nativeBinding.ActivationCosts:new Dictionary<string,NativeActivationCost>();
        var nativeEnergy=native is null?new Dictionary<string,NativeEnergyOutput>():NativeEnergyGraph.Abilities(nativeBinding!,ship).ToDictionary(a=>a.Id,a=>NativeEnergyGraph.Read(nativeBinding!,a,native));
        AttributeDefinition Constant(double n, string unit) => new(unit, new() { Value = n, Unit = unit });
        graph.Objects.Add(new() { Id = "target", Kind = "ship", Attributes = new() {
            ["maxSpeed"] = Constant(ship.MaxSpeed, "m/s"), ["lockRange"] = Constant(ship.BaseLockRange, "m"),
            ["lockDuration"] = Constant(ship.BaseLockDurationSeconds, "s"), ["damageTaken"] = Constant(1, "scalar") } });
        var lockTimeAttribute=ship.Targeting is null?"lockDuration":"lockDurationMultiplier";
        if(ship.Targeting is {} targeting){graph.Objects[0].Attributes.Remove("lockDuration");graph.Objects[0].Attributes[lockTimeAttribute]=Constant(1,"scalar");graph.Objects[0].Attributes["scanResolution"]=Constant(targeting.ScanResolutionMm,"mm");}
        graph.Objects[0].Attributes["remoteRepairReceived"]=Constant(ship.RemoteAssistance.Multiplier,"scalar");
        graph.Objects[0].Attributes["energyWarfareReceived"]=Constant(ship.EnergyWarfareMultiplier,"scalar");
        foreach(var channel in RechargeTimingSystem.Channels)
            if(RechargeTimingSystem.Resource(ship,channel) is {} resource)
                graph.Objects[0].Attributes[RechargeTimingSystem.Attribute(channel)!]=Constant(RechargeTimingSystem.Baseline(resource,channel),RechargeTimingSystem.Unit(channel));
        if(ship.SignatureRadiusMeters is double signature)graph.Objects[0].Attributes["signatureRadius"]=Constant(signature,"m");
        if(ship.SensorStrengths is {} sensors)foreach(var b in SensorStrength.Bindings)graph.Objects[0].Attributes[b.Name]=Constant(SensorStrength.Value(sensors,b.Channel),"scalar");
        if(ship.PhysicalMotion is {} physical){
            graph.Objects[0].Attributes["mass"]=Constant(physical.MassKilograms,"kg");
            graph.Objects[0].Attributes["inertiaModifier"]=Constant(physical.InertiaModifier,"scalar");
        }
        var defense=ship.Defense??ship.Fighter?.Settings.Members[0].Defense;
        if(defense is not null)foreach(var layer in defense.Layers)
        {
            foreach(var (component,value) in new[]{("Em",layer.Resonances.Em),("Explosive",layer.Resonances.Explosive),("Kinetic",layer.Resonances.Kinetic),("Thermal",layer.Resonances.Thermal)})
                graph.Objects[0].Attributes[layer.Name+component]=Constant(value,"scalar");
        }
        foreach (var a in ship.Abilities) {
            graph.Objects.Add(new() { Id = "ability." + a.Id, Kind = "ability", Attributes = new() {
                ["damage"] = Constant(a.Damage,"hp"), ["cycle"] = Constant(a.CycleUs / 1e6,"s"),
                ["range"] = Constant(a.Range,"m"), ["capacitorCost"] = Constant(a.CapacitorCost,"gj") } });
            if(a.Repair is not null)graph.Objects[^1].Attributes["repairAmount"]=Constant(a.Repair.Amount,"hp");
            if(a.Turret is not null) {
                graph.Objects[^1].Attributes["turretTracking"]=Constant(a.Turret.Tracking,"scalar");
                graph.Objects[^1].Attributes["turretFalloff"]=Constant(a.Turret.FalloffMeters,"m");
            }
            if(a.MissileApplication is not null) {
                graph.Objects[^1].Attributes["explosionRadius"]=Constant(a.MissileApplication.ExplosionRadiusMeters,"m");
                graph.Objects[^1].Attributes["explosionVelocity"]=Constant(a.MissileApplication.ExplosionVelocityMetersPerSecond,"m/s");
            }
            if(a.Mechanism is "missile" or "breacherPod" or "defender") {
                graph.Objects[^1].Attributes["missileSpeed"]=Constant(a.MissileSpeed,"m/s");
                graph.Objects[^1].Attributes["flightTime"]=Constant(a.FlightLifetimeUs/1e6,"s");
            }
        }
        if(native is not null){
            if(CommandBursts.CapacityReceiver(world,ship.Id))graph.Objects[0].Attributes["armorCapacity"]=Constant(native["ship/265"].Value,"hp");
            if(ship.SensorStrengths is not null)foreach(var b in SensorStrength.Bindings)graph.Objects[0].Attributes[b.Name]=Constant(native["ship/"+b.Attribute].Value,"scalar");
            if(ship.Targeting is not null)graph.Objects[0].Attributes["scanResolution"]=Constant(native["ship/564"].Value,"mm");
            graph.Objects[0].Attributes["energyWarfareReceived"]=Constant(native["ship/2045"].Value,"scalar");
            foreach(var channel in RechargeTimingSystem.Channels)
                if(RechargeTimingSystem.Resource(ship,channel) is not null)
                    graph.Objects[0].Attributes[RechargeTimingSystem.Attribute(channel)!]=Constant(RechargeTimingSystem.NativeValue(native["ship/"+RechargeTimingSystem.NativeAttribute(channel)].Value,channel),RechargeTimingSystem.Unit(channel));
            foreach(var a in ship.Abilities.Where(a=>NativeModuleEffects.Manages(nativeBinding!,a.Id))){var output=NativeModuleEffects.Read(nativeBinding!,a,native);var node=graph.Objects.Single(o=>o.Id=="ability."+a.Id);node.Attributes["cycle"]=Constant(output.CycleUs/1e6,"s");node.Attributes["range"]=Constant(output.Range,"m");}
            foreach(var a in ship.Abilities.Where(a=>NativeBurstJammer.Manages(nativeBinding!,a.Id))){var output=NativeBurstJammer.Read(a.Id,native);var node=graph.Objects.Single(o=>o.Id=="ability."+a.Id);node.Attributes["cycle"]=Constant(output.CycleUs/1e6,"s");node.Attributes["range"]=Constant(output.RadiusMeters,"m");}
            foreach(var a in ship.Abilities.Where(a=>NativeSmartbomb.Manages(nativeBinding!,a.Id))){var output=NativeSmartbomb.Read(a,native);var node=graph.Objects.Single(o=>o.Id=="ability."+a.Id);node.Attributes["cycle"]=Constant(output.CycleSeconds,"s");node.Attributes["range"]=Constant(output.RadiusMeters,"m");node.Attributes["damage"]=Constant(output.VolleyDamage,"hp");}
            foreach(var a in ship.Abilities.Where(a=>a.Breacher is not null)){
                var p=NativeBreacherPod.Read(a.Id,native,a.Breacher!);var node=graph.Objects.Single(o=>o.Id=="ability."+a.Id);
                node.Attributes["cycle"]=Constant(p.CycleUs/1e6,"s");node.Attributes["range"]=Constant(p.RangeMeters,"m");
            }
            foreach(var a in ship.Abilities.Where(NativeDefender.Is)){
                var p=NativeDefender.Read(a.Id,native,a.Defender!);var node=graph.Objects.Single(o=>o.Id=="ability."+a.Id);
                node.Attributes["cycle"]=Constant(p.CycleUs/1e6,"s");node.Attributes["damage"]=Constant(p.VolleyDamageHP,"hp");
                node.Attributes["missileSpeed"]=Constant(p.SpeedMetersPerSecond,"m/s");node.Attributes["flightTime"]=Constant(p.FlightLifetimeUs/1e6,"s");
            }
            foreach(var (ability,binding) in nativeCosts)graph.Objects.Single(o=>o.Id=="ability."+ability).Attributes["capacitorCost"]=Constant(NativeActivationCostGraph.Read(ability,binding,native),"gj");
            foreach(var (ability,output) in nativeEnergy){
                var node=graph.Objects.Single(o=>o.Id=="ability."+ability);
                node.Attributes["cycle"]=Constant(output.CycleUs/1e6,"s");node.Attributes["range"]=Constant(output.OptimalMeters,"m");
            }
            foreach(var ability in NativeWeaponOutputGraph.Weapons(ship)){
                var output=NativeWeaponOutputGraph.Read(ability,native);var node=graph.Objects.Single(o=>o.Id=="ability."+ability.Id);
                node.Attributes["damage"]=Constant(output.Damage,"hp");node.Attributes["cycle"]=Constant(output.CycleUs/1e6,"s");
                if(NativeVorton.Is(ability))node.Attributes["range"]=Constant(NativeVorton.Read(ability.Id,native).Range,"m");
            }
            graph.Objects[0].Attributes["remoteRepairReceived"]=Constant(native["ship/2116"].Value,"scalar");
            foreach(var ability in ship.Abilities.Where(PropulsionSystem.IsPropulsion))graph.Objects.Single(o=>o.Id=="ability."+ability.Id).Attributes["cycle"]=Constant(NativePropulsionGraph.Cycle(ability.Id,native)/1e6,"s");
            foreach(var binding in NativeRepairGraph.Bindings(ship)){var node=graph.Objects.Single(o=>o.Id=="ability."+binding.AbilityId);node.Attributes["repairAmount"]=Constant(native[binding.Key].Value,"hp");node.Attributes["cycle"]=Constant(NativeRepairGraph.Cycle(ship.Abilities.Single(a=>a.Id==binding.AbilityId),native)/1e6,"s");}
            foreach(var binding in NativeDefenseGraph.Bindings(ship))graph.Objects[0].Attributes[binding.AttributeName]=Constant(native[binding.Key].Value,"scalar");
            foreach(var (name,id,unit) in new[]{("lockRange",76,"m"),("maxSpeed",37,"m/s"),("signatureRadius",552,"m"),("mass",4,"kg"),("inertiaModifier",70,"scalar")})
                graph.Objects[0].Attributes[name]=Constant(native["ship/"+id].Value,unit);
            foreach(var binding in NativeWeaponGraph.Bindings(ship)){
                var node=graph.Objects.Single(o=>o.Id=="ability."+binding.AbilityId);var name=WeaponAttribute(binding.Channel)!;
                var unit=binding.Channel switch{EffectChannel.TurretTracking=>"scalar",EffectChannel.MissileExplosionVelocity or EffectChannel.MissileFlightSpeed=>"m/s",EffectChannel.MissileFlightTime=>"s",_=>"m"};
                node.Attributes[name]=Constant(native[binding.Key].Value*binding.Scale,unit);
            }
        }
        if(nativeDrone is not null){
            foreach(var name in new[]{"armorCapacity","hullCapacity"})if(nativeDrone.Ship.ContainsKey(name))graph.Objects[0].Attributes[name]=Constant(nativeDrone.Ship[name],"hp");
            NativeDroneRuntime.Apply(graph,ship,nativeDrone);
        }
        NativeFighterMotion.Apply(world,ship,graph);
        NativeFighterSensors.Apply(world,ship,graph);
        FighterShieldSystem.Overlay(world,ship,graph);
        if(fighterDamage is not null)foreach(var (id,weapon) in fighterDamage){
            var attributes=graph.Objects.Single(o=>o.Id=="ability."+id).Attributes;
            attributes["damage"]=Constant(weapon.PerMemberDamage,"hp");attributes["cycle"]=Constant(weapon.CycleUs/1e6,"s");attributes["range"]=Constant(weapon.RangeMeters,"m");
        }
        ModeSystem.AddModifiers(graph, ship);
        FighterJump.AddSignatureModifiers(graph,world,ship);
        ShipMicroJumpRuntime.AddSignatureModifiers(graph,world,ship);
        if(ship.Fighter is {} fighters){
            graph.Objects.Add(new(){Id="squadron",Kind="fighterSquadron"});
            var targets=ship.Abilities.Where(a=>Mechanisms.IsDamage(a.Mechanism)).Select(a=>"ability."+a.Id).ToList();
            if(targets.Count>0)graph.Modifiers.Add(new(){Id="squadron.members",SourceId="squadron",Target=new(){Ids=targets},Attribute="damage",Operation="multiply",Value=new(){Value=fighters.LivingMembers}});
        }
        foreach (var effect in effects.Where(e => !ActionConstraintSystem.Binary(e.Channel)&&e.Channel!=EffectChannel.Propulsion&&e.Channel is not (EffectChannel.WarpScrambleStatus or EffectChannel.ModuleActivationBlock or EffectChannel.WarpStabilization or EffectChannel.InterdictionNullification or EffectChannel.InterdictionEmission or EffectChannel.CommandBurst)))
        {
            if(effect.Channel==EffectChannel.BreacherReceived){if(native is null)throw new EngineException("BREACHER_NATIVE_BINDING","Protection receiver requires native graph.");continue;}
            if(nativeDrone is not null&&NativeDroneRuntime.Manages(effect.Channel))continue;
            if(SensorStrength.Manages(effect.Channel)){
                if(ship.SensorStrengths is null)throw new EngineException("TARGET_SENSOR_STRENGTH_REQUIRED","Sensor strength effect requires explicit sensors.");
                if(native is null)AddPercentEffect(graph,effect,SensorStrength.Name(effect.Channel)!,["target"],ranges[effect.Id]?.EffectivePercent??effect.Percent);
                continue;
            }
            if(native is not null&&effect.Channel==EffectChannel.EnergyWarfareReceived)continue;
            if(RechargeTimingSystem.Attribute(effect.Channel) is {} resourceAttribute){
                if(RechargeTimingSystem.TargetFailure(ship,effect.Channel) is not null)throw new EngineException("RECHARGE_RESOURCE_REQUIRED","Recharge effect requires a positive-capacity resource.");
                if(native is null)AddPercentEffect(graph,effect,resourceAttribute,["target"],effect.Percent);
                continue;
            }
            if(native is not null&&(effect.Channel is EffectChannel.LockRange or EffectChannel.ScanResolution||NativeMotionGraph.Manages(effect.Channel)||AbilityAttribute(effect.Channel) is not null&&effect.Channel!=EffectChannel.ActivationCost||DefenseAttribute(effect.Channel) is not null||effect.Channel==EffectChannel.RemoteRepairReceived))continue;
            var weaponAttribute=AbilityAttribute(effect.Channel);
            if(weaponAttribute is not null) {
                var targets=ship.Abilities.Where(a=>AbilityEligible(effect.Channel,a)&&(effect.Channel!=EffectChannel.ActivationCost||!nativeCosts.ContainsKey(a.Id))).Select(a=>"ability."+a.Id).ToList();
                if(targets.Count==0)continue;
                AddPercentEffect(graph,effect,weaponAttribute,targets,ranges[effect.Id]?.EffectivePercent??effect.Percent);
                continue;
            }
            var attribute = effect.Channel switch { EffectChannel.MaxSpeed => "maxSpeed", EffectChannel.LockRange => "lockRange",
                EffectChannel.Mass=>"mass",EffectChannel.InertiaModifier=>"inertiaModifier",EffectChannel.RemoteRepairReceived=>"remoteRepairReceived",EffectChannel.EnergyWarfareReceived=>"energyWarfareReceived",
                EffectChannel.LockDuration => lockTimeAttribute, EffectChannel.ScanResolution=>"scanResolution", EffectChannel.SignatureRadius=>"signatureRadius", _ => DefenseAttribute(effect.Channel)??throw new EngineException("EFFECT_CHANNEL", effect.Channel.ToString()) };
            AddPercentEffect(graph,effect,attribute,["target"],ranges[effect.Id]?.EffectivePercent??effect.Percent);
        }
        var propulsion=PropulsionSystem.AddModifiers(graph,ship,effects,native is null);
        if(Doomsdays.Immobile(world,shipId))graph.Objects[0].Attributes["maxSpeed"]=Constant(0,"m/s");
        var traces = new AttributeEvaluator(graph).EvaluateAll();
        var effectiveSensors=ship.SensorStrengths is null?null:SensorStrength.Read(id=>traces["target/"+SensorStrength.Bindings.Single(b=>b.Attribute==id).Name].Final.Value);
        if(effectiveSensors is not null)SensorStrength.Validate(effectiveSensors);
        var energyWarfare=traces["target/energyWarfareReceived"].Final.Value;EnergyWarfare.Validate(energyWarfare);
        foreach(var channel in RechargeTimingSystem.Channels)
            if(RechargeTimingSystem.Resource(ship,channel) is {Definition.Capacity:>0}){
                var value=traces["target/"+RechargeTimingSystem.Attribute(channel)].Final.Value;
                if(RechargeTimingSystem.IsTime(channel))RechargeTimingSystem.ValidateSeconds(value);else RechargeTimingSystem.ValidateCapacity(value);
            }
        var receiver=new RemoteAssistanceSettings(ship.RemoteAssistance.Allowed&&!effects.Any(e=>e.Channel is EffectChannel.RemoteRepairInhibit or EffectChannel.InterdictionEmission),traces["target/remoteRepairReceived"].Final.Value);
        RemoteRepairMath.ValidateReceiver(receiver);
        var effectivePhysical=ship.PhysicalMotion is null?null:new PhysicalMotionParameters(traces["target/mass"].Final.Value,traces["target/inertiaModifier"].Final.Value);
        var response=effectivePhysical?.ResponseSeconds??ship.InertiaSeconds;
        if(response is double responseSeconds)MotionSystem.ValidateTime(responseSeconds);
        if(ship.SignatureRadiusMeters is not null&&traces["target/signatureRadius"].Final.Value is <=0 or >1e9)
            throw new EngineException("CAPABILITY_RANGE","Effective signature must be positive and bounded.");
        if(ship.Targeting is not null&&traces["target/scanResolution"].Final.Value is <=0 or >1e9)throw new EngineException("CAPABILITY_RANGE","Effective scan resolution must be positive and bounded.");
        if (traces["target/maxSpeed"].Final.Value is < 0 or > 1e9 || traces["target/lockRange"].Final.Value is < 0 or > 1e9
            || traces["target/"+lockTimeAttribute].Final.Value is < .001 or > 3600)
            throw new EngineException("CAPABILITY_RANGE", "Combined effects exceed the synthetic capability budget.");
        var abilities = ship.Abilities.ToDictionary(a => a.Id, a => {
            double Read(string name) => traces["ability." + a.Id + "/" + name].Final.Value;
            var damage = Read("damage"); var seconds = Read("cycle"); var range = Read("range"); var cost = Read("capacitorCost");
            var moduleEffects=native is not null&&NativeModuleEffects.Manages(nativeBinding!,a.Id)?NativeModuleEffects.Read(nativeBinding!,a,native):null;
            double? repairAmount=a.Repair is null?null:Read("repairAmount");
            if(repairAmount is <0 or >1e9)throw new EngineException("CAPABILITY_RANGE","Effective repair amount must be nonnegative and bounded.");
            if (damage is < 0 or > 1e9 || seconds is < .001 or > 3600 || range is < 0 or > 1e9 || cost is < 0 or > 1e9)
                throw new EngineException("CAPABILITY_RANGE", "Combined ability modifiers exceed the synthetic budget.");
            var turret=a.Turret is null?null:a.Turret with{Tracking=Read("turretTracking"),FalloffMeters=Read("turretFalloff")};
            var missile=a.MissileApplication is null?null:a.MissileApplication with{ExplosionRadiusMeters=Read("explosionRadius"),ExplosionVelocityMetersPerSecond=Read("explosionVelocity")};
            if(turret is not null)TurretMath.Validate(turret);if(missile is not null)MissileMath.Validate(missile);
            var speed=a.Mechanism is "missile" or "breacherPod" or "defender"?Read("missileSpeed"):0;var flight=a.Mechanism is "missile" or "breacherPod" or "defender"?Read("flightTime"):0;
            if((a.Mechanism is "missile" or "breacherPod" or "defender")&&(speed<=0||speed>1e9||flight<.001||flight>3600))
                throw new EngineException("CAPABILITY_RANGE","Missile speed must be positive and bounded; flight time must be 1ms..1h.");
            return new AbilityCapabilities(damage, checked((long)Math.Round(seconds * 1e6)), range, cost){Defender=a.Defender is null?null:NativeDefender.Read(a.Id,native!,a.Defender) with{CycleUs=checked((long)Math.Round(seconds*1e6)),CapacitorCostGJ=cost,SpeedMetersPerSecond=speed,FlightLifetimeUs=checked((long)Math.Round(flight*1e6))},Breacher=a.Breacher is null?null:NativeBreacherPod.Read(a.Id,native!,a.Breacher) with{CycleUs=checked((long)Math.Round(seconds*1e6)),CapacitorCostGJ=cost,SpeedMetersPerSecond=speed,FlightLifetimeUs=checked((long)Math.Round(flight*1e6)),RangeMeters=range},BreachControlPolicy=NativeBreachControl.Is(world,ship,a)?NativeBreachControl.Policy:null,Phenomena=NativePhenomena.Is(world,ship,a)?NativePhenomena.Parameters(a.Id,native!):null,EmergencyHullPolicy=NativeEmergencyHull.Is(world,ship,a)?NativeEmergencyHull.Policy:null,BurstJammer=a.BurstJammer is null?null:native is null?a.BurstJammer:NativeBurstJammer.Read(a.Id,native).Settings,FighterEcmPolicy=NativeFighterEcm.Is(world,ship,a)?NativeFighterEcm.Policy:null,FighterPerMemberDamage=fighterDamage?.GetValueOrDefault(a.Id)?.PerMemberDamage,Available=!ModuleThermal.IsBurned(ship,a.Id)&&NativeEmergencyHull.ActivationFailure(world,ship,a) is null&&NativeBreachControl.ActivationFailure(world,ship,a) is null,FighterAttack=fighterDamage?.GetValueOrDefault(a.Id)?.Application??a.FighterAttack,Vorton=NativeVorton.Is(a)?NativeVorton.Read(a.Id,native!).Settings:a.Vorton,Turret=turret,MissileApplication=missile,
                MissileSpeed=speed,FlightLifetimeUs=checked((long)Math.Round(flight*1e6)),RepairAmount=repairAmount,Energy=nativeDrone?.Energy??NativeFighterNeutralization.Sample(world,ship,a)??(nativeEnergy.TryGetValue(a.Id,out var energyOutput)?energyOutput.Payload:a.Energy),
                Propulsion=a.Effects.FirstOrDefault(e=>e.Channel==EffectChannel.Propulsion)?.Propulsion is {} p?(native is null?p:NativePropulsionGraph.Parameters(a.Id,p.Kind,native)):null,NativeEffects=nativeDrone?.Effects??NativeFighterEcm.Sample(world,ship,a)??NativeFighterSupportControl.Sample(world,ship,a)??NativeFighterInterception.Sample(world,ship,a)??moduleEffects?.Effects};
        });
        return new(traces["target/maxSpeed"].Final.Value, traces["target/lockRange"].Final.Value,
            ship.Targeting is null?traces["target/lockDuration"].Final.Value:null,
            EcmSources(effects), traces,
            effects.Select(e => new EffectContribution(e.Id, e.SourceId, e.AbilityId, e.Channel, ranges[e.Id]?.EffectivePercent??e.Percent, e.ExpiresAtUs){NativeModeReceiver=e.NativeModeReceiver,RangeApplication=ranges[e.Id],WarpStrength=e.WarpStrength,ModuleBlock=e.ModuleBlock,Scrambler=e.Scrambler,BubbleImmunity=e.BubbleImmunity,Emitter=e.Emitter,FocusedInterdiction=e.FocusedInterdiction}).ToArray(),
            traces["target/damageTaken"].Final.Value, abilities) {
                MicroJumpWarpRestriction=CapitalMicroJump.WarpRestriction(world,shipId,world.TimeUs,world.EventSequence+1),
                EffectiveDroneBay=droneBay?.Bay??ship.DroneBay,NativeDroneControlTrace=droneBay?.Trace,ModuleActivationBlocks=ModuleActivationBlocks.Read(nativeBinding,native),WarpStatus=WarpDisruption.Status(native??fighterTackle)??(nativeDrone is null?null:WarpDisruption.Status(nativeDrone.Traces,world.NativeDrones[ship.Id].Body.GraphItemId)),FighterTackleTypeId=ship.Fighter?.Settings.TackleReceiver?.TypeId,FighterTackleTraces=fighterTackle,SensorStrengths=effectiveSensors,
                ScanResolutionMm=ship.Targeting is null?null:traces["target/scanResolution"].Final.Value,
                LockDurationMultiplier=ship.Targeting is null?1:traces["target/lockDurationMultiplier"].Final.Value,
                FighterBusy=world.FighterActivations.Where(a=>a.SquadronId==shipId&&FighterMwd.BusyUntil(world,a)>world.TimeUs).Select(Wire.Clone).ToArray(),
                FighterService=FighterServiceSystem.View(world,shipId),
                EnergyWarfareMultiplier=energyWarfare,RemoteAssistance=receiver,PhysicalMotion=effectivePhysical,InertiaSeconds=response,Propulsion=propulsion,NativeGraphTraces=native,NativeDroneTraces=nativeDrone?.Traces,
                ActionConstraints=effects.Where(e=>e.Channel is EffectChannel.MwdInhibit or EffectChannel.RemoteRepairInhibit or EffectChannel.FighterJumpInhibit or EffectChannel.InterdictionEmission).Select(e=>new ActionConstraintView(e.Id,e.SourceId,e.AbilityId,e.Channel==EffectChannel.MwdInhibit?"activate_microwarpdrive":e.Channel==EffectChannel.FighterJumpInhibit?"activate_fighter_microjump":"receive_remote_assistance",e.ExpiresAtUs)).Concat(effects.Where(e=>e.Scrambler is not null&&ship.Fighter is not null).SelectMany(e=>ship.Abilities.Where(a=>a.FighterAbility?.MovementEffectId is int id&&WarpScrambler.Stops(e,id)).Select(a=>new ActionConstraintView(e.Id,e.SourceId,e.AbilityId,FighterMwd.IsMwd(a)?"activate_microwarpdrive":"activate_fighter_microjump",e.ExpiresAtUs)))).ToArray(),
                FighterMissileReceiverTrace=native?.GetValueOrDefault("ship/2189")??(nativeDrone is null?null:nativeDrone.Traces.GetValueOrDefault(world.NativeDrones[ship.Id].Body.GraphItemId+"/2189"))??fighterTackle?.GetValueOrDefault("ship/2189"),
                VortonReceiverTrace=native?.GetValueOrDefault("ship/6186")??(nativeDrone is null?null:nativeDrone.Traces.GetValueOrDefault(world.NativeDrones[ship.Id].Body.GraphItemId+"/6186"))??fighterTackle?.GetValueOrDefault("ship/6186"),
                SignatureRadiusMeters=ship.SignatureRadiusMeters is null?null:traces["target/signatureRadius"].Final.Value,
                DefenseResonances=defense is null ? new Dictionary<string,DamageVector>() : defense.Layers.ToDictionary(l=>l.Name,l=>new DamageVector(
                    traces["target/"+l.Name+"Em"].Final.Value,traces["target/"+l.Name+"Explosive"].Final.Value,
                    traces["target/"+l.Name+"Kinetic"].Final.Value,traces["target/"+l.Name+"Thermal"].Final.Value))
            };
    }

    public static string? LockFailure(WorldState world, ShipState ship, ShipState target)
    {
        if(NativeCloaking.ActionFailure(ship,world.TimeUs,CloakedAction.LockTarget) is string cloakFailure)return cloakFailure;
        if(NativeCloaking.Hidden(target)||NativeJumpCloaking.Protected(target,world.TimeUs))return "TARGET_NOT_VISIBLE";
        if (target.Destroyed) return "TARGET_DESTROYED";
        if(!DroneSystem.InSpace(ship)||!DroneSystem.InSpace(target))return "ENTITY_NOT_IN_SPACE";
        if(!SensorSystem.Visible(world,ship.Team,target))return "TARGET_NOT_VISIBLE";
        var view = ship.Capabilities ?? Query(world, ship.Id);
        if (view.EcmSources.Count > 0 && !view.EcmSources.Contains(target.Id)) return "ECM_SOURCE_EXCEPTION";
        return (target.Position - ship.Position).Length() > view.LockRange ? "OUT_OF_RANGE" : null;
    }
    internal static void End(EffectState effect, long timeUs, string reason)
    { effect.Status = "ended"; effect.EndedAtUs = timeUs; effect.EndReason = reason; }

    public static void Validate(WorldState world)
    {
        LocalSensorBoosting.ValidateHistory(world);LocalWeaponBoosting.ValidateHistory(world);
        NativeLocalEffectGraph.ValidateHistory(world);
        var ecmAttempts=EcmSystem.ValidateHistory(world);
        if (world.Effects.Count > 50000 || world.Effects.Select(e => e.Id).Distinct().Count() != world.Effects.Count)
            throw new EngineException("EFFECT_STATE", "Effect identities must be unique and bounded.");
        var active = world.Effects.Where(e => e.Status == "active").ToArray();
        if (active.Select(e => (e.SourceId, e.AbilityId, Identity:e.CommandBurst is {} burst?"buff:"+burst.BuffId:"rule:"+e.RuleId, e.TargetId)).Distinct().Count() != active.Length)
            throw new EngineException("EFFECT_STATE", "A source cannot stack its own refreshed payload.");
        if(active.Where(e=>e.Channel==EffectChannel.Propulsion).GroupBy(e=>e.TargetId).Any(g=>g.Count()>1))
            throw new EngineException("EFFECT_STATE","Multiple propulsion cycles on one ship.");
        foreach (var e in world.Effects)
        {
            var source = world.Ships.FirstOrDefault(s => s.Id == e.SourceId);
            var ability = source?.Abilities.FirstOrDefault(a => a.Id == e.AbilityId);
            var target = world.Ships.FirstOrDefault(s => s.Id == e.TargetId);
            if(source is not null&&(e.Status=="active"&&e.CommandBurst is null&&e.StasisProbe is null&&e.BurstProjector is null&&ModuleThermal.IsBurned(source,e.AbilityId)||e.EndReason=="MODULE_BURNED_OUT"&&!world.ModuleBurnouts.Any(b=>b.ShipId==e.SourceId&&b.ModuleId==e.AbilityId&&b.TimeUs==e.EndedAtUs&&b.Sequence<e.EndEventSequence)))throw new EngineException("CHECKPOINT_EFFECT","Effect burnout lifecycle differs from module history.");
            if(source is not null&&ability is not null&&long.TryParse(e.CauseId,out var scriptSequence))ability=ChargeSwitching.WithState(ScriptSwitching.Template(world,source,ChargeSwitching.Template(world,source,ability,scriptSequence),scriptSequence),ability);
            var payload = e.BurstProjector is not null?NativeBurstProjector.Payload(world,e):e.StasisProbe is not null?StasisProbes.Payload(world,e.SourceId):e.PulsedReceiver is not null?PulsedReceiverEffects.Payload(world,e.SourceId):ability?.Effects.FirstOrDefault(p => p.RuleId == e.RuleId && p.Channel == e.Channel);
            if (ability is null || !world.Ships.Any(s => s.Id == e.TargetId)
                ||e.Channel==EffectChannel.ScanResolution&&target?.Targeting is null
                || payload is null
                || e.StartEventSequence is null||e.StartEventSequence<=0||e.StartEventSequence>world.EventSequence
                || !long.TryParse(e.CauseId,out var cause)||cause<=0||cause>=e.StartEventSequence
                || e.EndEventSequence is long endSequence&&endSequence<=e.StartEventSequence
                || !Enum.IsDefined(e.Channel) || !CommandBursts.ValidValue(e.CommandBurst,e.Percent)
                || !double.IsFinite(e.Range) || e.Range < 0 || e.StartedAtUs < 0 || e.StartedAtUs > world.TimeUs || e.ExpiresAtUs <= e.StartedAtUs
                || e.Status is not ("active" or "ended")
                || (e.Status == "active" && (e.EndedAtUs is not null || e.EndReason is not null || e.ExpiresAtUs <= world.TimeUs))
                || (e.Status == "active" && (e.CommandBurst is null&&e.StasisProbe is null&&e.BurstProjector is null&&!DroneSystem.InSpace(source!) || !DroneSystem.InSpace(target!) || (e.MaintainRange
                    && (!ability.Active || ability.TargetId != e.TargetId || (source!.Position - target!.Position).Length() > (e.FalloffMeters is double falloff?RangedEffects.Maximum(e.Range,falloff):e.Range)))))
                || (e.Status == "ended" && (e.EndedAtUs is null || e.EndReason is null || e.EndedAtUs < e.StartedAtUs || e.EndedAtUs > world.TimeUs)))
                throw new EngineException("EFFECT_STATE", "Invalid lifecycle: " + e.Id);
            if(e.StasisProbe is not null){StasisProbes.ValidateEffect(world,e,payload!);continue;}
            if(e.BurstProjector is not null){NativeBurstProjector.ValidateEffect(world,e,payload!);continue;}
            if(e.PulsedReceiver is not null){PulsedReceiverEffects.Validate(world,e,payload!);continue;}
            var scriptWorld=CommandBursts.At(NativeDroneRuntime.Historical(world,cause),cause);
            if(world.NativeDrones.ContainsKey(source!.Id))scriptWorld=NativeModeRuntime.Historical(NativeDroneRuntime.Historical(scriptWorld,cause),cause);
            if(world.FittingGraphs.GetValueOrDefault(source!.Id)?.TacticalModes is not null&&e.ActivationModeId!=NativeModeRuntime.At(world,source,cause))
                throw new EngineException("EFFECT_MODE_HISTORY","Native effect activation mode differs from recorded history.");
            var sampledWorld = scriptWorld with { Ships = scriptWorld.Ships.Select(s => s.Id == source!.Id ? s with { CurrentModeId = e.ActivationModeId } : s).ToList() };
            var sampledAbility=Query(CommandBursts.SourceSample(sampledWorld,cause),source!.Id).Abilities[e.AbilityId];
            payload=sampledAbility.NativeEffects?.Single(p=>p.RuleId==e.RuleId)??payload;
            SourceCycleRestriction.Validate(payload);
            if(payload.IntrinsicSourceRestriction&&e.Status=="ended"
                &&(e.EndReason is not ("EXPIRED" or "REFRESHED" or "SOURCE_UNAVAILABLE" or "MODULE_BURNED_OUT")
                    ||e.EndReason=="EXPIRED"&&e.EndedAtUs!=e.ExpiresAtUs))
                throw new EngineException("EFFECT_STATE","Intrinsic source cost cannot end with target maintenance or before its paid expiry.");
            if(NativeFighterSupportControl.Is(world,source,ability)){var activation=world.FighterActivations.SingleOrDefault(a=>a.Sequence==cause)??throw new EngineException("CHECKPOINT_FIGHTER_SUPPORT_CONTROL","Missing member sample.");payload=NativeFighterSupportControl.Sample(world,source,ability,activation.Members.Count)!.Single(p=>p.RuleId==e.RuleId);}
            if(NativeFighterInterception.Is(world,source,ability)){var activation=world.FighterActivations.SingleOrDefault(a=>a.Sequence==cause)??throw new EngineException("CHECKPOINT_FIGHTER_INTERCEPTION","Missing member sample.");payload=NativeFighterInterception.Sample(world,source,ability,activation.Members.Count)!.Single(p=>p.RuleId==e.RuleId);}
            payload=NativeFighterEcm.SampleAt(world,source,ability,cause)?.Single(p=>p.RuleId==e.RuleId)??payload;
            var nativeReceiver=NativeModeRuntime.SampleReceiver(scriptWorld,scriptWorld.Ships.Single(s=>s.Id==e.TargetId),payload);
            var resistance = target!.EffectResistances.GetValueOrDefault(e.Channel);
            var chance = payload.Ecm is null?payload.Chance * (!payload.IntrinsicSourceRestriction&&ActionConstraintSystem.Binary(e.Channel) ? 1 - resistance : 1):
                ecmAttempts.TryGetValue(e.Id,out var attempt)?attempt.Roll.Chance:throw new EngineException("ECM_HISTORY","ECM effect lacks its attempt.");
            if (source!.Modes.Count == 0 ? e.ActivationModeId is not null : !source.Modes.Any(m => m.Id == e.ActivationModeId))
                throw new EngineException("EFFECT_STATE", "Unknown activation mode.");
            var sampledRange = sampledAbility.Range;
            var sampledDuration=payload.DurationMode=="paid_cycle"?sampledAbility.CycleUs:payload.DurationUs;
            if (e.Id != CommandBursts.EffectId(e.CauseId,e.RuleId,e.TargetId,e.CommandBurst is not null) || e.ActivationOrdinal <= 0 || e.ActivationOrdinal > ability.Activations
                ||FighterJump.TargetFailure(target!,payload) is not null
                ||e.CommandBurst is not null&&e.CommandBurst.Policy!=NativePhenomena.Policy&&source!.Team!=target!.Team
                ||Wire.Hash(e.CommandBurst)!=Wire.Hash(payload.CommandBurst)||CommandBursts.TargetFailure(world,target!,payload,e.StartEventSequence) is not null
                ||e.FighterSupportControl!=payload.FighterSupportControl||NativeFighterSupportControl.TargetFailure(target!,payload) is not null
                ||e.RemoteTrackingBoost!=payload.RemoteTrackingBoost
                ||e.FighterInterception!=payload.FighterInterception||NativeFighterInterception.TargetFailure(world,target!,payload) is not null
                || e.FocusedInterdiction!=payload.FocusedInterdiction|| e.Emitter!=payload.Emitter||NativeInterdictionEmitter.TargetFailure(world,target!,payload) is not null|| e.BubbleImmunity!=payload.BubbleImmunity|| e.Scrambler!=payload.Scrambler|| e.ModuleBlock!=payload.ModuleBlock||ModuleActivationBlocks.TargetFailure(world,target!,payload) is not null
                || e.WarpStrength!=payload.WarpStrength||WarpDisruption.TargetFailure(world,target!,payload) is not null
                || e.NativeModeReceiver!=nativeReceiver||e.Percent != (nativeReceiver?.Percent??LocalSensorBoosting.Percent(target,payload)) || SensorDampening.Failure(target,payload) is not null
                ||SensorStrength.Failure(target,payload) is not null||!SensorBoosting.AppliedLegally(world,target,payload,e)
                ||RemoteTrackingBoosting.TargetFailure(world,target,payload) is not null
                ||e.Status=="active"&&SensorBoosting.Failure(world,target,payload) is not null||e.Range != sampledRange
                || e.Propulsion!=(e.Channel==EffectChannel.Propulsion?sampledAbility.Propulsion:payload.Propulsion)||e.FalloffMeters!=payload.FalloffMeters
                || e.StackingGroup != payload.StackingGroup || e.MaintainRange != payload.MaintainRange
                || e.ExpiresAtUs - e.StartedAtUs != sampledDuration || !payload.IntrinsicSourceRestriction&&!payload.LocalSensorBoost&&!payload.LocalWeaponBoost&&!payload.RemoteTrackingBoost&&target.EffectImmunities.Contains(e.Channel)
                || (ability.Mechanism=="selfEffect"||payload.IntrinsicSourceRestriction)&&e.SourceId!=e.TargetId
                || DeterministicRandom.EffectSample(world.Seed, e.SourceId, e.AbilityId, e.ActivationOrdinal, e.RuleId, e.TargetId) >= chance
                || (e.Status == "active" && e.EndEventSequence is not null)
                || (e.Status == "ended" && (e.EndEventSequence is null || e.EndEventSequence <= 0 || e.EndEventSequence > world.EventSequence
                    || e.EndReason is not ("SOURCE_UNAVAILABLE" or "TARGET_UNAVAILABLE" or "EXPIRED" or "SOURCE_DEACTIVATED" or "TARGET_CHANGED" or "OUT_OF_RANGE" or "REFRESHED" or "SOURCE_LOCK_LOST" or "PROPULSION_INHIBITED" or "SENSOR_ASSISTANCE_BLOCKED" or "TRACKING_ASSISTANCE_BLOCKED" or "MODULE_BURNED_OUT"))))
                throw new EngineException("EFFECT_STATE", "Effect state disagrees with its rule or outcome: " + e.Id);
        }
        ActionConstraintSystem.Validate(world);WarpStabilizer.ValidateHistory(world);
    }
}
