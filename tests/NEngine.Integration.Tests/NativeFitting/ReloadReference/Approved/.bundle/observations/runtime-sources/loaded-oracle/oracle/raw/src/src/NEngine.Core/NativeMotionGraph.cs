using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeMotionBinding(EveFittingGraphSnapshot Snapshot,Dictionary<string,PropulsionSettings> Propulsion)
{
    public Dictionary<string,NativeAncillaryRepairBinding> AncillaryRepairs { get; init; } = [];
    public string? AncillaryRepairPolicy { get; init; }
    public Dictionary<string,NativeMutadaptiveRepairBinding> MutadaptiveRepairs { get; init; } = [];
    public string? MutadaptiveRepairPolicy { get; init; }
    public Dictionary<string,NativeReactiveArmorBinding> ReactiveArmor { get; init; } = [];
    public string? ReactiveArmorPolicy { get; init; }
    public Dictionary<string,EveDefenderInput> Defenders { get; init; } = [];
    public NativeDefenderExperiment? DefenderExperiment { get; init; }
    public string? AutoTargetingPolicy { get; init; }
    public Dictionary<string,EveBreacherPodInput> BreacherPods { get; init; } = [];
    public string? BreacherPolicy { get; init; }
    public Dictionary<string,NativeBreachControlBinding> BreachControl { get; init; } = [];
    public Dictionary<string,EveCommandBurstInput> CommandBursts { get; init; } = [];
    public Dictionary<string,NativePhenomenaBinding> Phenomena { get; init; } = [];
    public Dictionary<string,NativeBurstProjectorBinding> BurstProjectors { get; init; } = [];
    public string? BurstProjectorPolicy { get; init; }
    public Dictionary<string,EveFocusedInterdictionInput> FocusedInterdiction { get; init; } = [];
    public Dictionary<string,EveCycleModeInput> CycleModes { get; init; } = [];
    public Dictionary<string,EveBastionInput> Bastions { get; init; } = [];
    public Dictionary<string,EveShipMicroJumpInput> ShipJumps { get; init; } = [];
    public NativeCloakBinding? Cloaking { get; init; }
    public EveCrystalBattleInventoryInput? CrystalInventory { get; init; }
    public NativeTacticalModes? TacticalModes { get; init; }
    public string? EntropicPolicy { get; init; }
    public string? SmartbombPolicy { get; init; }
    public string? VortonPolicy { get; init; }
    public NativeBombRegistry? Bombs { get; init; }
    public string? BurstJammerPolicy { get; init; }
    public Dictionary<string,NativeEmergencyHullBinding> EmergencyHull { get; init; } = [];
    public WeaponHeatBinding? WeaponHeat { get; init; }
    public Dictionary<string,NativeActivationCost> ActivationCosts { get; init; } = [];
    public Dictionary<string,NativeChargeRegistry> ChargeVariants { get; init; } = [];
    public Dictionary<string,NativeScriptRegistry> ScriptVariants { get; init; } = [];
    public EveAmmoCargoInput? AmmoCargo { get; init; }
}
public static class NativeMotionGraph
{
    public static bool Manages(EffectChannel channel)=>channel is EffectChannel.MaxSpeed or EffectChannel.SignatureRadius or EffectChannel.Mass or EffectChannel.InertiaModifier;
    public static TargetCountLimits Validate(NativeMotionBinding binding,ShipState ship)
    {
        var traces=binding.Snapshot.EvaluateBase(binding.Snapshot.Source);
        CrystalRuntime.ValidateNative(binding,ship,traces);
        NativeVorton.Validate(binding,ship,traces);
        NativeModeRuntime.Validate(binding,ship);
        NativeEntropic.Validate(binding,ship);NativeSmartbomb.Validate(binding,ship);NativeBomb.Validate(binding,ship);
        NativeFocusedInterdiction.Validate(binding,ship);NativeShipMicroJump.Validate(binding,ship,traces);
        var targetCounts=TargetCounts.ValidateNative(ship,traces);
        NativeLockingGraph.Validate(ship,traces);
        SensorStrength.ValidateNative(ship,traces);
        EcmSystem.ValidateNative(ship,traces);
        NativeBurstJammer.Validate(binding,ship,traces);
        NativeEwarGraph.Validate(binding,ship,traces);NativeWarpDisruptionGraph.Validate(binding,ship,traces);
        LocalSensorBoosting.ValidateNative(binding,ship,traces);
        NativeLocalEffectGraph.Validate(binding,ship,traces);WarpStabilizer.Validate(binding,ship,traces);NativeNullifier.Validate(binding,ship,traces);NativeInterdictionEmitter.Validate(binding,ship,traces);
        NativeEmergencyHull.Validate(binding,ship,traces);
        NativeBreacherPod.Validate(binding,ship);NativeBreachControl.Validate(binding,ship,traces);NativeAutoTargeting.Validate(binding,ship);NativeDefender.Validate(binding,ship);
        NativeActivationCostGraph.Validate(binding,ship);NativeCommandBurst.Validate(binding,ship);NativePhenomena.Validate(binding,ship);NativeBurstProjector.Validate(binding,ship);
        NativeAncillaryRepair.Validate(binding,ship);
        NativeMutadaptiveRepair.Validate(binding,ship);
        NativeReactiveArmor.Validate(binding,ship,traces);
        NativeEnergyGraph.Validate(binding,ship,traces);
        NativeWeaponGraph.Validate(ship,traces);
        NativeWeaponOutputGraph.Validate(ship,traces);
        NativeDefenseGraph.Validate(ship,traces);
        NativeRepairGraph.Validate(ship,traces);
        EnergyWarfare.ValidateNative(ship,traces);
        foreach(var channel in RechargeTimingSystem.Channels)
            if(RechargeTimingSystem.Resource(ship,channel) is {} resource&&
                (!traces.TryGetValue("ship/"+RechargeTimingSystem.NativeAttribute(channel),out var timing)||timing.UnitId!=RechargeTimingSystem.NativeUnit(channel)
                    ||RechargeTimingSystem.NativeValue(timing.Value,channel)!=RechargeTimingSystem.Baseline(resource,channel)))
                throw new EngineException("NATIVE_RECHARGE_BINDING","Recharge time differs from retained native graph.");
        if(ship.PhysicalMotion is null||ship.SignatureRadiusMeters is null
            ||traces["ship/37"].Value!=ship.MaxSpeed||traces["ship/552"].Value!=ship.SignatureRadiusMeters
            ||traces["ship/4"].Value!=ship.PhysicalMotion.MassKilograms||traces["ship/70"].Value!=ship.PhysicalMotion.InertiaModifier)
            throw new EngineException("NATIVE_MOTION_BINDING","Native motion baseline differs from the retained fitting graph.");
        var payloads=ship.Abilities.SelectMany(a=>a.Effects.Where(e=>e.Channel==EffectChannel.Propulsion).Select(e=>(a.Id,e.Propulsion))).ToDictionary(x=>x.Id,x=>x.Propulsion);
        if(Wire.Hash(payloads)!=Wire.Hash(binding.Propulsion))throw new EngineException("NATIVE_MOTION_BINDING","Propulsion payloads differ from native binding.");
        foreach(var (id,p) in binding.Propulsion){
            PropulsionSystem.Validate(p);
            if(NativePropulsionGraph.Cycle(id,traces)!=ship.Abilities.Single(a=>a.Id==id).CycleUs||NativePropulsionGraph.Parameters(id,p.Kind,traces)!=p)
                throw new EngineException("NATIVE_PROPULSION_BINDING","Baseline propulsion parameters or duration differ from native graph.");
            var prefix="module."+id+"/";
            if(traces[prefix+"796"].Value!=p.MassAdditionKilograms||traces[prefix+"567"].Value!=p.Thrust||traces[prefix+"20"].Value!=p.SpeedBonusPercent
                ||p.Kind=="microwarpdrive"&&traces[prefix+"554"].Value!=p.SignatureBonusPercent)
                throw new EngineException("NATIVE_MOTION_BINDING","Propulsion settings differ from native module attributes.");
        }
        return targetCounts;
    }
    public static IReadOnlyDictionary<string,DogmaTrace>? Query(WorldState world,ShipState ship,IReadOnlyList<EffectState> effects,IReadOnlyDictionary<string,RangedEffectApplication?> ranges,IReadOnlyList<int>? additionalShipAttributes=null)
    {
        if(!world.FittingGraphs.TryGetValue(ship.Id,out var binding))return null;
        binding=NativeHicModeVariants.ForShip(binding,ship);
        if(binding.TacticalModes is not null){effects=NativeModeRuntime.LiveEffects(world,ship,effects);ranges=effects.ToDictionary(e=>e.Id,e=>RangedEffects.Sample(world,e));}
        effects=CommandBursts.LivePropulsion(world,ship,effects.ToArray());
        var graph=NativeModeRuntime.Graph(world,ship,binding);
        NativeBreachControl.Overlay(graph,effects);
        CommandBursts.Overlay(graph,effects);
        NativeCloaking.Overlay(graph,ship,binding);
        NativeShipMicroJump.Overlay(graph,world,ship);
        NativeFocusedInterdiction.Overlay(graph,effects);WarpDisruption.Overlay(graph,effects);WarpScrambler.Overlay(graph,effects);NativeNullifier.Overlay(graph,effects);NativeInterdictionEmitter.Overlay(graph,effects);ModuleActivationBlocks.Overlay(graph,effects);
        var localSensors=LocalSensorBoosting.Overlay(world,graph,ship,effects);
        var propulsion=effects.Where(e=>e.Channel==EffectChannel.Propulsion).ToArray();
        if(propulsion.Length>1)throw new EngineException("PROPULSION_ACTIVE_LIMIT","Only one propulsion cycle can affect a ship.");
        var propulsionEvaluator=new DogmaEvaluator(graph);
        NativePropulsionGraph.Evaluate(binding,propulsionEvaluator);
        foreach(var effect in propulsion){
            if(effect.SourceId!=ship.Id||!binding.Propulsion.TryGetValue(effect.AbilityId,out var p))
                throw new EngineException("NATIVE_MOTION_BINDING","Active propulsion differs from fitted native module.");
            var module=graph.Items.Single(i=>i.Id=="module."+effect.AbilityId);
            if(NativePropulsionGraph.Parameters(effect.AbilityId,p.Kind,propulsionEvaluator.Traces())!=effect.Propulsion){
                // During atomic renewal the old paid thrust and the prospective hot/cold
                // module coexist. Validate the old packet against its actual paid heat cycle;
                // never rewrite that packet or use it as the next cycle's module parameters.
                if(effect.ExpiresAtUs!=world.TimeUs||!long.TryParse(effect.CauseId,out var cause)
                    ||!world.WeaponHeatCycles.Any(c=>c.ShipId==ship.Id&&c.AbilityId==effect.AbilityId&&c.ActivationSequence==cause&&c.Status=="completed"&&c.EndedAtUs==world.TimeUs))
                    throw new EngineException("NATIVE_MOTION_BINDING","Active propulsion differs from fitted native module.");
                var paid=WeaponOverload.PaidContext(world,ship.Id,effect.AbilityId,cause);
                var paidGraph=NativeModeRuntime.Graph(paid,paid.Ships.Single(s=>s.Id==ship.Id),binding);
                var paidEvaluator=new DogmaEvaluator(paidGraph);NativePropulsionGraph.Evaluate(binding,paidEvaluator);
                if(NativePropulsionGraph.Parameters(effect.AbilityId,p.Kind,paidEvaluator.Traces())!=effect.Propulsion)
                    throw new EngineException("NATIVE_MOTION_BINDING","Retained propulsion differs from its paid heat sample.");
                var sample=effect.Propulsion!;
                module=module with{Id="paid."+effect.Id,Attributes=new(){
                    [20]=new(sample.SpeedBonusPercent,"paid_propulsion"),[567]=new(sample.Thrust,"paid_propulsion"),
                    [796]=new(sample.MassAdditionKilograms,"paid_propulsion"),[554]=new(sample.SignatureBonusPercent,"paid_propulsion")}};
                graph.Items.Add(module);
            }
            graph.Modifiers.AddRange(EvePropulsion.Compile(graph,module,p.Kind=="microwarpdrive"?6730:6731));
        }
        foreach(var effect in effects.Where(e=>Manages(e.Channel))){
            var target=effect.Channel switch{EffectChannel.MaxSpeed=>37,EffectChannel.SignatureRadius=>552,EffectChannel.Mass=>4,_=>70};
            var id="external."+effect.Id;
            // Percent has already passed receiver resistance; distance remains live.
            DogmaRuntimeSource.AddPercent(graph,id,ranges[effect.Id]?.EffectivePercent??effect.Percent,"runtime_effect");
            var group=effect.StackingGroup is "signature" or "webifier"?"default":effect.StackingGroup??"default";
            graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,"ship",target,6,effect.StackingGroup is not null,0,group));
        }
        var weapons=NativeWeaponGraph.Bindings(ship);NativeWeaponGraph.Overlay(graph,ship,weapons,effects,ranges);
        NativeActivationCostGraph.Overlay(graph,binding,effects);
        NativeWeaponOutputGraph.Overlay(graph,ship,effects,ranges);
        var externalSensors=localSensors.Count==0?effects:effects.Where(e=>!localSensors.Contains(e.Id)).ToArray();
        NativeLockingGraph.Overlay(graph,externalSensors,e=>ranges[e.Id]?.EffectivePercent??e.Percent,ship.Targeting is not null);
        if(ship.SensorStrengths is not null)SensorStrength.Overlay(graph,externalSensors,e=>ranges[e.Id]?.EffectivePercent??e.Percent);
        RechargeTimingSystem.NativeOverlay(graph,effects);
        EnergyWarfare.Overlay(graph,effects);
        var defense=NativeDefenseGraph.Bindings(ship);NativeDefenseGraph.Overlay(graph,defense,effects);
        var repairs=NativeRepairGraph.Bindings(ship);NativeRepairGraph.Overlay(graph,repairs,effects);
        SystemRepairBonuses.Overlay(graph,ship,world.RemoteRepairEnvironment);
        NativeMutadaptiveRepair.Overlay(world,graph,ship);
        NativeReactiveArmor.Overlay(world,graph,ship);
        var evaluator=new DogmaEvaluator(graph);
        NativeMutadaptiveRepair.ValidateParameters(binding,ship,evaluator);
        NativeReactiveArmor.Evaluate(binding,evaluator);
        NativeEntropic.ValidateParameters(binding,ship,evaluator);NativeSmartbomb.Evaluate(binding,evaluator);NativeBomb.ValidateLive(binding,evaluator,ship);NativeShipMicroJump.Evaluate(binding,evaluator);
        NativeActivationCostGraph.Evaluate(binding,evaluator);NativeCommandBurst.Evaluate(binding,evaluator);NativePhenomena.Evaluate(binding,evaluator);NativeBurstProjector.Evaluate(binding,evaluator);ModuleActivationBlocks.Evaluate(binding,evaluator);
        NativeEnergyGraph.Evaluate(binding,ship,evaluator);
        NativeFocusedInterdiction.Evaluate(binding,evaluator);NativeEwarGraph.Evaluate(binding,evaluator);NativeWarpDisruptionGraph.Evaluate(binding,evaluator);
        if(graph.Definitions.ContainsKey(104))evaluator.Evaluate("ship",104);
        if(graph.Definitions.ContainsKey(1470))evaluator.Evaluate("ship",1470);
        if(graph.Definitions.ContainsKey(1538))evaluator.Evaluate("ship",1538);
        NativeLocalEffectGraph.Evaluate(binding,evaluator);WarpStabilizer.Evaluate(binding,evaluator);NativeNullifier.Evaluate(binding,evaluator);NativeInterdictionEmitter.Evaluate(binding,evaluator);
        NativeBurstJammer.Evaluate(binding,evaluator);
        NativeBreacherPod.Evaluate(binding,evaluator);
        NativeDefender.Evaluate(binding,evaluator);
        NativeBreachControl.Evaluate(binding,evaluator);
        if(graph.Definitions.ContainsKey(6255))evaluator.Evaluate("ship",6255);
        NativePropulsionGraph.Evaluate(binding,evaluator);
        foreach(var attribute in new[]{4,70,37,552,76})evaluator.Evaluate("ship",attribute);
        if(binding.TacticalModes is not null)foreach(var attribute in new[]{1985,2112,2113})evaluator.Evaluate("ship",attribute);
        if(ship.Targeting is not null)evaluator.Evaluate("ship",564);
        if(ship.SensorStrengths is not null)foreach(var b in SensorStrength.Bindings)evaluator.Evaluate("ship",b.Attribute);
        foreach(var weapon in weapons)evaluator.Evaluate(weapon.ItemId,weapon.AttributeId);
        NativeWeaponOutputGraph.Evaluate(ship,evaluator);NativeVorton.Evaluate(ship,evaluator);NativeAutoTargeting.Evaluate(ship,evaluator);
        foreach(var layer in defense)evaluator.Evaluate("ship",layer.AttributeId);
        foreach(var repair in repairs){evaluator.Evaluate(repair.ItemId,repair.AttributeId);evaluator.Evaluate(repair.ItemId,73);}
        evaluator.Evaluate("ship",854);evaluator.Evaluate("ship",2116);
        evaluator.Evaluate("ship",2045);VortonReceiver.Evaluate(evaluator,"ship");FighterMissileReceiver.Evaluate(evaluator,"ship");
        if(ship.EcmReceiver is not null){evaluator.Evaluate("ship",2253);evaluator.Evaluate("ship",872);}
        foreach(var channel in RechargeTimingSystem.Channels)
            if(RechargeTimingSystem.Resource(ship,channel) is not null)evaluator.Evaluate("ship",RechargeTimingSystem.NativeAttribute(channel));
        if(CommandBursts.CapacityReceiver(world,ship.Id))evaluator.Evaluate("ship",265);
        foreach(var attribute in additionalShipAttributes??[])evaluator.Evaluate("ship",attribute);
        return evaluator.Traces();
    }
}
