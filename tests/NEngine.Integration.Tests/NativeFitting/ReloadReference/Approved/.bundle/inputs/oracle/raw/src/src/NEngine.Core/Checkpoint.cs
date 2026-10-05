namespace NEngine.Core;

public sealed record Checkpoint
{
    public int SchemaVersion { get; init; } = 1;
    public string EngineVersion { get; init; } = Simulation.EngineVersion;
    public string EngineBuildHash { get; init; } = CurrentBuildHash;
    public string ControllerRuntimeId { get; init; } = "none";
    public static string CurrentBuildHash => Wire.Hash(new
    {
        assembly = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(typeof(Checkpoint).Assembly.Location))),
        runtime = Environment.Version.ToString(), architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString()
    });
    public required string RunId { get; init; }
    public string? ParentRunId { get; init; }
    public required Scenario Scenario { get; init; }
    public required string ScenarioHash { get; init; }
    public required string RulesHash { get; init; }
    public required WorldState World { get; init; }
    public required string StateHash { get; init; }
    public Dictionary<string, string> Policies { get; init; } = [];
    public Dictionary<string, string> PolicyHashes { get; init; } = [];
    public static Checkpoint Create(Scenario scenario, WorldState world, Dictionary<string, string> policies, string? runId = null, string? parent = null, string controllerRuntimeId = "none") => new()
    {
        RunId = runId ?? Guid.NewGuid().ToString("N"), ParentRunId = parent,
        ControllerRuntimeId = controllerRuntimeId,
        Scenario = Wire.Clone(scenario), ScenarioHash = Wire.Hash(scenario), RulesHash = Wire.Hash(scenario.Attributes),
        World = Wire.Clone(world), StateHash = Wire.Hash(world), Policies = new(policies),
        PolicyHashes = policies.ToDictionary(p => p.Key, p => Wire.Hash(p.Value))
    };
    public void Validate(string controllerRuntimeId = "none")
    {
        if (SchemaVersion != 1 || EngineVersion != Simulation.EngineVersion) throw new EngineException("CHECKPOINT_VERSION", "Checkpoint requires its original engine version.");
        if (EngineBuildHash != CurrentBuildHash || ControllerRuntimeId != controllerRuntimeId)
            throw new EngineException("CHECKPOINT_BUILD", "Checkpoint requires its original engine/runtime build.");
        // Reject malformed nested DoT rows before hashing their computed damage/defense properties.
        NativeBreacherPod.ValidateShape(World);
        NativeDefender.ValidateShape(World);
        NativeBurstProjector.ValidateShape(World);
        CarriedEntities.ValidateShape(World);
        if (ScenarioHash != Wire.Hash(Scenario) || RulesHash != Wire.Hash(Scenario.Attributes) || StateHash != Wire.Hash(World)
            || Wire.Hash(PolicyHashes) != Wire.Hash(Policies.ToDictionary(p => p.Key, p => Wire.Hash(p.Value))))
            throw new EngineException("CHECKPOINT_HASH", "Checkpoint data or script hash mismatch.");
        var initial = WorldFactory.Create(Scenario);
        EntityCommandPolicy.Validate(World);
        if(World.PhenomenaEmissions is null||World.PhenomenaEmissions.Any(e=>e is null))
            throw new EngineException("CHECKPOINT_PHENOMENA","Non-null paid phenomena emission history required.");
        BattleFuelAccounts.Validate(World,initial);
        NativePhenomena.ValidateHistory(World);
        TransportDoomsdayHistory.Validate(World,initial);
        BeamDoomsdayHistory.Validate(World,initial);
        DoomsdayHistory.Validate(World,initial);
        NaniteRepairHistory.Validate(World,initial);
        if(Wire.Hash(World.ProbeLaunchers)!=Wire.Hash(initial.ProbeLaunchers)||World.ProbeEntities is null||World.ProbeEntities.Count>4096||World.ProbeLaunchers.Count==0&&World.ProbeEntities.Count!=0)throw new EngineException("CHECKPOINT_PROBES","Scenario-bound probe definitions and bounded complete production history required.");
        if(Wire.Hash(World.StasisProbeLaunchers)!=Wire.Hash(initial.StasisProbeLaunchers)||World.StasisProbes is null||World.StasisProbes.Count>4096||World.StasisProbeLaunchers.Count==0&&World.StasisProbes.Count!=0)throw new EngineException("CHECKPOINT_STASIS_PROBES","Scenario-bound sources and complete probe history required.");
        if(Wire.Hash(World.WarpProbeLaunchers)!=Wire.Hash(initial.WarpProbeLaunchers)||World.WarpProbes is null||World.WarpProbes.Count>4096||World.WarpProbeLaunchers.Count==0&&World.WarpProbes.Count!=0)throw new EngineException("CHECKPOINT_WARP_PROBES","Scenario-bound native sources and complete bounded probe history required.");
        Hacking.Validate(World,initial);CollectionSites.Validate(World,initial);MiningSurvey.Validate(World,initial);DirectionalScanning.Validate(World,initial);
        ModePayments.Validate(World,initial);
        ModeEventHistory.Validate(initial,World);
        ModeRuntimeHistory.Validate(initial,World);
        DroneDefenseHistory.Validate(initial,World);
        if(World.RemoteRepairEnvironment!=initial.RemoteRepairEnvironment)throw new EngineException("CHECKPOINT_REPAIR_ENVIRONMENT","Permanent system repair profile differs from the scenario.");
        SystemRepairBonuses.ValidateWorld(World);
        if(World.Memory is null||!World.Memory.Keys.Order(StringComparer.Ordinal).SequenceEqual(initial.Memory.Keys.Order(StringComparer.Ordinal)))
            throw new EngineException("CHECKPOINT_MEMORY","Controller memory must match the scenario teams.");
        foreach(var memory in World.Memory.Values){
            if(memory is null||memory.Length>16384)throw new EngineException("CHECKPOINT_MEMORY","Controller memory exceeds its output contract.");
            try{using var document=System.Text.Json.JsonDocument.Parse(memory,new System.Text.Json.JsonDocumentOptions{AllowDuplicateProperties=false,MaxDepth=64});}
            catch(System.Text.Json.JsonException){throw new EngineException("CHECKPOINT_MEMORY","Controller memory must be unambiguous valid JSON.");}
        }
        if(Wire.Hash(initial.FittingGraphs)!=Wire.Hash(World.FittingGraphs))throw new EngineException("CHECKPOINT_NATIVE_GRAPH","Saved fitting graphs differ from the scenario.");
        if(Wire.Hash(initial.NativeDrones)!=Wire.Hash(World.NativeDrones))throw new EngineException("CHECKPOINT_NATIVE_DRONE","Saved native drone bindings differ from the scenario.");
        if(Wire.Hash(initial.NativeFighters)!=Wire.Hash(World.NativeFighters))throw new EngineException("CHECKPOINT_NATIVE_FIGHTER","Saved fighter bindings differ from scenario.");
        DroneSystem.Validate(World,initial);
        FighterSystem.Validate(World,initial);
        BombSystem.Validate(World,initial);NativeBomb.ValidateHistory(World);DetachedEnergy.ValidateHistory(World);BombLockbreaking.ValidateHistory(World);
        SpatialTransit.Validate(World,initial);
        NativeObservatories.Validate(World,initial);
        NativeCloaking.Validate(World,initial);
        NativeJumpCloaking.Validate(World,initial);
        SensorSystem.Validate(World,initial);
        if (!initial.Ships.Select(s => s.Id).SequenceEqual(World.Ships.Select(s => s.Id))
            || World.Seed != initial.Seed || World.TimeLimitUs!=initial.TimeLimitUs || World.TimeLimitUs is long limit&&World.TimeUs>limit
            || World.TimeUs < 0 || World.TimeUs > 3600_000_000L || World.NextDecisionUs <= World.TimeUs)
            throw new EngineException("CHECKPOINT_STATE", "Invalid world identity or clock.");
        if (World.Missiles.Select(m => m.Id).Distinct().Count() != World.Missiles.Count) throw new EngineException("CHECKPOINT_STATE", "Duplicate missiles.");
        if(World.Ships.Any(s=>s.RemoteAssistance is null))throw new EngineException("CHECKPOINT_STATE","Recipient assistance settings are missing.");
        ScriptSwitching.Validate(World);
        ChargeSwitching.Validate(World);
        ModuleThermal.Validate(World,initial);
        WeaponOverload.Validate(World);
        EffectSystem.Validate(World);
        NativeBreachControl.ValidateHistory(World);NativeBreacherPod.ValidateHistory(World,initial);NativeDefender.ValidateHistory(World);
        FighterMwd.Validate(World);
        FighterJump.Validate(World);
        OrdinaryShipDestructions.Validate(World);
        ShipMicroJumpRuntime.Validate(World,initial);
        NativeWarpPayment.Validate(World);
        NativeWarpTravel.Validate(World);
        InterdictionEmitters.Validate(World);Interdiction.Validate(World,initial);WarpEntry.Validate(World,initial);
        ModeSystem.Validate(World);
        NativeEntropic.ValidateHistory(World);
        NativeMutadaptiveRepair.ValidateHistory(World);
        NativeReactiveArmor.ValidateHistory(World);
        NativeBurstProjector.ValidateHistory(World);
        RepairSystem.Validate(World);
        foreach (var ship in World.Ships)
        {
            CrystalSwitching.Validate(World,ship);
            var definition = initial.Ships.Single(s => s.Id == ship.Id);
            if((ship.Defense is null)!=(definition.Defense is null))
                throw new EngineException("CHECKPOINT_STATE","Defense representation changed.");
            if(ship.Defense is not null)
            {
                LayeredDamage.Validate(ship.Defense);
                if(ship.ShieldRecharge is {} recharge&&ship.Defense.Layers[0].Capacity!=recharge.Capacity)
                    throw new EngineException("CHECKPOINT_RESOURCE","Shield layer capacity differs from its resource curve.");
                // Drone layer history is checked above; burst worlds require complete execution replay below.
                // Only these opted-in dynamic capacities may differ from the immutable scenario definition.
                var dynamicDroneCapacity=World.NativeDrones.TryGetValue(ship.Id,out var droneBinding)
                    &&droneBinding.Experiment.DefenseCapacityPolicy==DefenseCapacitySystem.Policy;
                var restoredDefinition=ship.Defense with{Layers=ship.Defense.Layers.Select((l,i)=>l with{
                    Hitpoints=definition.Defense!.Layers[i].Hitpoints,
                    Capacity=(i==0&&ship.ShieldRecharge is not null||dynamicDroneCapacity&&l.Name is "armor" or "hull"||CommandBursts.CapacityReceiver(initial,ship.Id)&&l.Name=="armor")?definition.Defense!.Layers[i].Capacity:l.Capacity}).ToList()};
                if(Wire.Hash(restoredDefinition)!=Wire.Hash(definition.Defense)
                    || ship.Hitpoints!=ship.Defense.TotalHitpoints || ship.Destroyed!=ship.Defense.Destroyed)
                    throw new EngineException("CHECKPOINT_STATE","Layer definitions, derived HP or death state differ.");
            }
            ResourceSystem.Validate(ship,definition,World.TimeUs);
            RechargeTimingSystem.Validate(World,ship);
            MotionSystem.Validate(ship,definition,World.TimeUs);
            NavigationSystem.Validate(ship,World);
            WorldFactory.CheckVector(ship.Position); WorldFactory.CheckVector(ship.Velocity);
            if (ship.CommandedVelocity is not null) WorldFactory.CheckVector(ship.CommandedVelocity);
            if (!double.IsFinite(ship.Hitpoints) || ship.Hitpoints < 0 || !double.IsFinite(ship.Capacitor) || ship.Capacitor < 0)
                throw new EngineException("CHECKPOINT_STATE", "Invalid resources.");
            if (ship.Team != definition.Team || ship.EnergyWarfareMultiplier!=definition.EnergyWarfareMultiplier || ship.RemoteAssistance!=definition.RemoteAssistance || ship.SignatureRadiusMeters!=definition.SignatureRadiusMeters || ship.MaxSpeed != definition.MaxSpeed || ship.BaseLockRange != definition.BaseLockRange
                || ship.BaseLockDurationSeconds != definition.BaseLockDurationSeconds||ship.Targeting!=definition.Targeting||ship.SensorDampeningReceiver!=definition.SensorDampeningReceiver||ship.SensorStrengths!=definition.SensorStrengths||ship.SensorBoostReceiver!=definition.SensorBoostReceiver||ship.EcmReceiver!=definition.EcmReceiver||ship.TargetCountLimits!=definition.TargetCountLimits
                || Wire.Hash(ship.EffectResistances) != Wire.Hash(definition.EffectResistances)
                || Wire.Hash(ship.EffectImmunities) != Wire.Hash(definition.EffectImmunities)
                || Wire.Hash(ship.Modes) != Wire.Hash(definition.Modes) || ship.ModeSwitchCooldownUs != definition.ModeSwitchCooldownUs
                || ship.InitialModeId!=definition.InitialModeId || (ship.ModeSwitches == 0 && ship.CurrentModeId != definition.CurrentModeId)
                || ship.Abilities.Count != definition.Abilities.Count || ship.Abilities.Select(a => a.Id).Distinct().Count() != ship.Abilities.Count)
                throw new EngineException("CHECKPOINT_STATE", "Immutable ship capabilities changed.");
            foreach (var ability in ship.Abilities)
            {
                var baselineAbility = definition.Abilities.FirstOrDefault(a => a.Id == ability.Id);
                var original=baselineAbility is null?null:ScriptSwitching.Template(World,ship,ChargeSwitching.Template(World,ship,baselineAbility));
                if(original is not null&&CrystalSwitching.Manages(ship,ability.Id)){
                    var source=CrystalSwitching.Source(World,ship)!;
                    var selected=CrystalSelectedGraph.Before(source,World.FittingGraphs[ship.Id].Snapshot,ship.CrystalLedger!,World.Seed);
                    original=CrystalSelectedGraph.Template(original,selected) with{Crystal=ability.Crystal,CrystalWear=ability.CrystalWear,Activations=0,ReadyAtUs=0};
                }
                if (original is null || ability.Ammo < 0 || ability.Ammo > FighterServiceSystem.Capacity(ship,ability,original.ReloadSettings?.Capacity??original.Ammo) || ability.Activations < 0
                    || ability.ReadyAtUs < 0 || (ability.TargetId is not null && !initial.Ships.Any(s => s.Id == ability.TargetId))
                    || Wire.Hash(ability with { ReactiveArmorProgress=original.ReactiveArmorProgress,MutadaptiveProgress=original.MutadaptiveProgress,AncillaryFueledActivations=0,DefenderLaunches=0,CrystalWear=original.CrystalWear,Ammo = original.Ammo, ReadyAtUs = 0, ReactivationReadyAtUs=0, Retry=null, Active = false, TargetId = null, Activations = 0, Spool = new(),BombDirection=original.BombDirection,BombAimPoint=original.BombAimPoint,BeamAim=original.Mechanism is "burstProjector" or "beamDoomsday" or "transportDoomsday"?original.BeamAim:ability.BeamAim,BeamEndAim=original.Mechanism is "beamDoomsday" or "transportDoomsday"?original.BeamEndAim:ability.BeamEndAim,FighterJumpDirection=original.FighterJumpDirection,Reload=original.Reload,AmmoConsumedByPool=original.AmmoConsumedByPool,ChargeChangeId=null }) != Wire.Hash(original))
                    throw new EngineException("CHECKPOINT_STATE", "Invalid ability definition/state.");
                if(ability.FighterJump is null?ability.FighterJumpDirection is not null:ability.FighterJumpDirection is not null&&!FighterJump.DirectionValid(ability.FighterJumpDirection)||ability.Active&&ability.FighterJumpDirection is null)throw new EngineException("CHECKPOINT_FIGHTER_JUMP","Invalid current jump direction.");
                if(ability.Bomb is null ? ability.BombDirection is not null : ability.BombDirection is null||Math.Abs(ability.BombDirection.Length()-1)>1e-12)
                    throw new EngineException("CHECKPOINT_BOMB","Invalid current bomb launch direction.");
                if(ability.BombDirection is not null)WorldFactory.CheckVector(ability.BombDirection);
                if(ability.BombAimPoint is {} aim){
                    WorldFactory.CheckVector(aim);
                    if(ship.Fighter is null||ability.Bomb is null)throw new EngineException("CHECKPOINT_BOMB","Only fighter bombs can retain a target point.");
                }
                Spooling.Validate(ability, ship, World);
                ActivationScheduling.Validate(World,ship,ability);
                AmmunitionSystem.ValidateConsumption(ability,ship,World);
                if(!CrystalSwitching.Manages(ship,ability.Id))CrystalRuntime.ValidateState(ability,World.Seed);
                ReloadSystem.ValidateState(ability,original,ship,World.TimeUs,FighterServiceSystem.Delivered(World,ship.Id,ability.Id));
            }
            AmmoCargoSystem.ValidateState(ship,definition,World);
            TargetLocking.Validate(World,ship);
            TargetCounts.ValidateState(ship);
            if (ship.Locks.Any(p => !initial.Ships.Any(s => s.Id == p.Key) || p.Value < 0)
                || ship.CompletedLocks.Distinct().Count() != ship.CompletedLocks.Count
                || ship.CompletedLocks.Any(id => !ship.Locks.ContainsKey(id) || ship.Locks[id] > World.TimeUs)
                || ship.LockProgress.Any(p => !ship.Locks.ContainsKey(p.Key) || !double.IsFinite(p.Value) || p.Value < 0 || p.Value > 1)
                || Wire.Hash(ship.Capabilities) != Wire.Hash(EffectSystem.Query(World, ship.Id)))
                throw new EngineException("CHECKPOINT_STATE", "Invalid locks or derived capabilities.");
        }
        foreach (var missile in World.Missiles)
        {
            if (!initial.Ships.Any(s => s.Id == missile.SourceId)
                || missile.Status is not ("inFlight" or "destroyed" or "expired" or "impacted" or "targetLost"))
                throw new EngineException("CHECKPOINT_STATE", "Invalid missile lifecycle or identity.");
            var original=initial.Ships.Single(s=>s.Id==missile.SourceId).Abilities.FirstOrDefault(a=>a.Id==missile.AbilityId);
            if(missile.Defender is not null||missile.TargetKind=="bomb"||original?.Defender is not null){
                if(original is null)throw new EngineException("CHECKPOINT_DEFENDER","Typed projectile source is absent.");
                NativeDefender.ValidateProjectile(World,missile,original);continue;
            }
            if(missile.TargetKind!="ship"||!initial.Ships.Any(s=>s.Id==missile.TargetId))throw new EngineException("CHECKPOINT_STATE","Ordinary missiles require an actual ship target.");
            if(original is not null&&long.TryParse(missile.ActivationId,out var launchSequence))original=ChargeSwitching.Template(World,initial.Ships.Single(s=>s.Id==missile.SourceId),original,launchSequence);
            if(initial.Ships.Single(s=>s.Id==missile.SourceId).Fighter is null&&missile.EmitterId is not null)
                throw new EngineException("CHECKPOINT_STATE","Ordinary projectile cannot claim a fighter member.");
            if(original is null||original.Mechanism is not ("missile" or "breacherPod")||(original.Breacher is not null)!=(missile.Breacher is not null)||missile.LaunchChargeKey!=original.ReloadSettings?.CargoKey||Wire.Hash(missile.DamageProfile)!=Wire.Hash(original.DamageProfile)
                ||!double.IsFinite(missile.Damage)||missile.Damage<0||!double.IsFinite(missile.Hitpoints)
                ||missile.SignatureRadiusMeters!=original.MissileSignatureRadiusMeters||missile.Hitpoints<0||missile.Hitpoints>original.MissileHp||missile.LaunchedAtUs<0||missile.LaunchedAtUs>World.TimeUs)
                throw new EngineException("CHECKPOINT_STATE","Invalid sampled projectile or damage profile.");
            if(!long.TryParse(missile.ActivationId,out var activation)||activation<=0||activation>World.EventSequence)
                throw new EngineException("CHECKPOINT_STATE","Invalid missile activation sequence.");
            var sampledEffects=World.Effects.Where(e=>e.TargetId==missile.SourceId&&EffectSystem.WeaponEligible(e.Channel,original)
                &&e.StartEventSequence<activation&&(e.EndEventSequence is null||e.EndEventSequence>activation)).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
            if(!missile.LaunchEffectIds.SequenceEqual(sampledEffects.Select(e=>e.Id)))
                throw new EngineException("CHECKPOINT_STATE","Missile application effects differ from launch history.");
            var historicalWorld=World;
            var source=World.Ships.Single(s=>s.Id==missile.SourceId);
            var launchMode=World.ModeHistory.Where(h=>h.ShipId==source.Id&&h.EffectSequence<activation).LastOrDefault()?.Current??source.InitialModeId;
            historicalWorld=historicalWorld with{Ships=World.Ships.Select(s=>s.Id==source.Id?ChargeSwitching.Historical(World,s,activation) with{CurrentModeId=launchMode}:s).ToList()};
            historicalWorld=ScriptSwitching.Historical(historicalWorld,activation);
            historicalWorld=historicalWorld with{Effects=MissileLaunchEffects.Restore(missile,NativeModeRuntime.LiveEffects(historicalWorld,historicalWorld.Ships.Single(s=>s.Id==source.Id),sampledEffects)).ToList()};
            var sampled=EffectSystem.Query(historicalWorld,missile.SourceId).Abilities[missile.AbilityId];
            if(missile.Breacher!=sampled.Breacher)throw new EngineException("CHECKPOINT_BREACHER","Paid pod parameters differ from launch-time native graph.");
            if(missile.LaunchCycleUs!=sampled.CycleUs||missile.LaunchSpoolCycles<0
                ||original.SpoolSettings is null&&missile.LaunchSpoolCycles!=0
                ||original.SpoolSettings is not null&&missile.LaunchSpoolCycles>=source.Abilities.Single(a=>a.Id==original.Id).Activations)
                throw new EngineException("CHECKPOINT_MISSILE_OUTPUT","Invalid launch cycle or spool sample.");
            if(source.Fighter is null){
                var spool=original.SpoolSettings is null?1:1+Math.Min(missile.LaunchSpoolCycles*original.SpoolSettings.StepPercent,original.SpoolSettings.MaximumBonusPercent)/100;
                var expected=sampled.Damage*spool;
                if(Math.Abs(missile.Damage-expected)>1e-9*Math.Max(1,expected))throw new EngineException("CHECKPOINT_MISSILE_OUTPUT","Missile damage differs from launch-time attributes.");
            }
            if(missile.Application!=sampled.MissileApplication||missile.Speed!=sampled.MissileSpeed
                ||missile.ExpiresAtUs!=missile.LaunchedAtUs+sampled.FlightLifetimeUs)
                throw new EngineException("CHECKPOINT_STATE","Missile application or flight differs from launch-time effects.");
        }
        ScriptFeedback.Validate(World);
        LockLifecycles.Validate(World);
        ReloadLifecycles.Validate(World);
        CrystalLifecycles.Validate(World);
        ScriptLifecycles.Validate(World);
        ScriptExecutions.Validate(World);
        WorldReplay.Validate(initial,World);
        if(!WorldReplay.Required(initial)&&World.NativeDrones.Values.Any(b=>b.Experiment.DefenseCapacityPolicy is not null))
            throw new EngineException("CHECKPOINT_DRONE_CAPACITY_DEVELOPMENT","Dynamic drone defense capacity history is not yet admitted for checkpoint restoration.");
    }
}
