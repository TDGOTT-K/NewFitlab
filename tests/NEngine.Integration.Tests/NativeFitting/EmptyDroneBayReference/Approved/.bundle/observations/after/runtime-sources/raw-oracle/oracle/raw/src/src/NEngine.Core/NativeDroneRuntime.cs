using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeDroneExperiment(string Policy,double LockDurationSeconds,double AcquisitionRangeMeters,double DockRangeMeters,double DockRelativeSpeedMetersPerSecond){ public CollectionDroneExperiment? CollectionExperiment {get;init;} public string? DefenseCapacityPolicy { get; init; } public string? UtilityPolicy {get;init;} }
public sealed record NativeDroneBinding(EveFittingGraphSnapshot Snapshot,EveDroneBodyInput Body,NativeDroneExperiment Experiment);
public sealed record NativeDroneQuery(IReadOnlyDictionary<string,DogmaTrace> Traces,Dictionary<string,double> Ship,Dictionary<string,double> Attack){ public List<EffectPayload>? Effects {get;init;} public EnergyPayload? Energy {get;init;} }

public static class NativeDroneRuntime
{
    public const string Policy="scripted-two-speed-live-carrier-v2";
    public static WorldState Historical(WorldState world,long sequence)=>ScriptSwitching.Historical(world with{Ships=world.Ships.Select(s=>ChargeSwitching.Historical(world,s,sequence)).ToList()},sequence);
    public static DogmaGraph CarrierGraph(WorldState world,ShipState owner){
        if(!world.FittingGraphs.TryGetValue(owner.Id,out var native))throw new EngineException("NATIVE_DRONE_CARRIER","Retained carrier fitting graph required.");
        return NativeModeRuntime.Graph(world,owner,native);
    }
    public static (DroneBaySettings Bay,DogmaTrace Trace)? CarrierBay(WorldState world,ShipState owner){
        if(owner.DroneBay is not {} bay||bay.UnavailableInventory.Count==0&&!world.NativeDrones.Keys.Any(id=>world.Ships.Any(s=>s.Id==id&&s.Drone?.Settings.OwnerId==owner.Id)))return null;
        var evaluator=new DogmaEvaluator(CarrierGraph(world,owner));var trace=evaluator.Evaluate("pilot",458);
        if(evaluator.Evaluate("pilot",352).Value!=bay.MaximumActive||evaluator.Evaluate("ship",283).Value!=bay.CapacityCubicMeters||evaluator.Evaluate("ship",1271).Value!=bay.BandwidthMegabits)
            throw new EngineException("NATIVE_DRONE_TRANSITION_UNSUPPORTED","Live drone count, bay volume and bandwidth transitions need their own state policy.");
        if(trace.UnitId!=1||!double.IsFinite(trace.Value)||trace.Value is <0 or >1e9)throw new EngineException("NATIVE_DRONE_CONTROL","Invalid live carrier control range.");
        return (bay with{ControlRangeMeters=trace.Value},trace);
    }
    static readonly HashSet<int> ChangingAttributes=[902,77,3153,3154,97,98,929,936,942,2822,238,239,240,241,20,554,309,566,767,349,351,6,73,68,84,83,37,508,552,4,70,64,51,160,54,158,482,55,263,479,2116,2045,208,209,210,211,109,110,111,113,267,268,269,270,271,272,273,274];
    static bool CanChange(int attribute,string? policy)=>ChangingAttributes.Contains(attribute)||policy==DefenseCapacitySystem.Policy&&attribute is 265 or 9;
    public static void ValidateModeTransition(EveCycleModeInput mode,string? defenseCapacityPolicy=null){
        var cold=new DogmaEvaluator(mode.Inactive.Graph);var hot=new DogmaEvaluator(mode.Active.Graph);
        foreach(var key in mode.Inactive.EvaluationKeys.Union(mode.Active.EvaluationKeys)){
            var slash=key.LastIndexOf('/');var item=key[..slash];var attribute=int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture);
            var guarded=item=="pilot"&&attribute==352||item=="ship"&&attribute is 283 or 1271
                ||item.StartsWith("drone.",StringComparison.Ordinal)&&!CanChange(attribute,defenseCapacityPolicy);
            if(guarded&&cold.Evaluate(item,attribute).Value!=hot.Evaluate(item,attribute).Value)
                throw new EngineException("CYCLE_MODE_DRONE_TRANSITION_UNSUPPORTED","Mode changes a drone state without a live transition policy: "+key,new(TypeId:mode.TypeId,InstanceId:mode.ModuleId));
        }
    }
    static void ValidateTransition(EveFitAnalysis before,EveFitAnalysis after){
        foreach(var key in before.Attributes.Keys.Union(after.Attributes.Keys)){
            var slash=key.LastIndexOf('/');var item=key[..slash];var attribute=int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture);
            if(item=="pilot"&&attribute==352||item=="ship"&&attribute is 283 or 1271||item.StartsWith("drone.",StringComparison.Ordinal)&&!ChangingAttributes.Contains(attribute)){
                if(before.Attributes.GetValueOrDefault(key)?.Value!=after.Attributes.GetValueOrDefault(key)?.Value)
                    throw new EngineException("NATIVE_DRONE_TRANSITION_UNSUPPORTED","Carrier transition changes a drone definition that has no live state adapter: "+key);
            }
        }
    }
    static void ValidateCarrierTransitions(NativeMotionBinding native){
        if(native.WeaponHeat is not {} heat)return;
        foreach(var variant in heat.Variants.Values.SelectMany(v=>v.Values))ValidateTransition(variant.Before,variant.After);
        if(heat.ThermalDamage is {} thermal)foreach(var variant in thermal.OfflineVariants.Values.SelectMany(v=>v.Values))ValidateTransition(variant.Before,variant.After);
    }
    public static void ValidatePolicy(NativeDroneExperiment p){
        NativeCollectionDrone.ValidatePolicy(p?.CollectionExperiment);
        if(p is null||p.Policy!=Policy||p.UtilityPolicy is not(null or NativeRepairDrone.Policy or NativeEwarDrone.Policy or NativeEcmEnergyDrone.Policy)||p.DefenseCapacityPolicy is not(null or DefenseCapacitySystem.Policy)||!double.IsFinite(p.LockDurationSeconds)||p.LockDurationSeconds is <.001 or >3600
            ||new[]{p.AcquisitionRangeMeters,p.DockRangeMeters,p.DockRelativeSpeedMetersPerSecond}.Any(v=>!double.IsFinite(v)||v<=0||v>1e9))
            throw new EngineException("NATIVE_DRONE_POLICY","Explicit bounded scripted two-speed experiment, lock and docking parameters required.");
    }
    static int[] Attributes(EffectChannel c)=>c switch{
        EffectChannel.MaxSpeed=>[37,508],EffectChannel.SignatureRadius=>[552],EffectChannel.Mass=>[4],EffectChannel.InertiaModifier=>[70],
        EffectChannel.TurretDamage=>[64],EffectChannel.TurretCycle=>[51],EffectChannel.TurretTracking=>[160],EffectChannel.TurretOptimal=>[54],EffectChannel.TurretFalloff=>[158],
        EffectChannel.CapacitorCapacity=>[482],EffectChannel.CapacitorRechargeTime=>[55],EffectChannel.ShieldCapacity=>[263],EffectChannel.ShieldRechargeTime=>[479],
        EffectChannel.RemoteRepairReceived=>[2116],EffectChannel.EnergyWarfareReceived=>[2045],
        _=>SensorStrength.Manages(c)?[SensorStrength.Bindings.Single(b=>b.Channel==c).Attribute]:Defense(c)
    };
    static int[] Defense(EffectChannel c){foreach(var row in ShipMetrics.DefenseAttributes)foreach(var pair in new[]{("Em",row.Em),("Explosive",row.Explosive),("Kinetic",row.Kinetic),("Thermal",row.Thermal)})if(string.Equals(c.ToString(),row.Name+pair.Item1,StringComparison.OrdinalIgnoreCase))return [pair.Item2];return [];}
    public static bool Manages(EffectChannel c)=>Attributes(c).Length!=0;
    public static NativeDroneQuery? Query(WorldState world,ShipState ship,IReadOnlyList<EffectState> effects,IReadOnlyDictionary<string,RangedEffectApplication?> ranges){
        if(!world.NativeDrones.TryGetValue(ship.Id,out var binding))return null;
        var owner=world.Ships.Single(s=>s.Id==ship.Drone!.Settings.OwnerId);var graph=CarrierGraph(world,owner);var item=binding.Body.GraphItemId;
        var baseline=new DogmaEvaluator(binding.Snapshot.Graph);var current=new DogmaEvaluator(graph);
        foreach(var key in binding.Snapshot.EvaluationKeys.Where(k=>k.StartsWith(item+"/",StringComparison.Ordinal))){var attribute=int.Parse(key[(item.Length+1)..],System.Globalization.CultureInfo.InvariantCulture);if(!CanChange(attribute,binding.Experiment.DefenseCapacityPolicy)&&current.Evaluate(item,attribute).Value!=baseline.Evaluate(item,attribute).Value)throw new EngineException("NATIVE_DRONE_TRANSITION_UNSUPPORTED","Combined carrier transitions change an unsupported drone attribute: "+key);}
        foreach(var effect in effects.Where(e=>Manages(e.Channel))){
            var id="drone.external."+effect.Id;
            DogmaRuntimeSource.AddPercent(graph,id,ranges[effect.Id]?.EffectivePercent??effect.Percent,"runtime_drone_effect","pilot");
            var stacking=effect.StackingGroup is "webifier" or "signature"?"default":effect.StackingGroup??"default";
            foreach(var attribute in Attributes(effect.Channel))graph.Modifiers.Add(new(id+"."+attribute,id,DogmaRuntimeSource.PercentAttribute,item,attribute,6,effect.StackingGroup is not null,0,stacking));
        }
        WarpDisruption.Overlay(graph,effects,item);
        var evaluator=new DogmaEvaluator(graph);evaluator.Evaluate(item,104);VortonReceiver.Evaluate(evaluator,item);FighterMissileReceiver.Evaluate(evaluator,item);
        double Read(int id)=>evaluator.Evaluate(item,id).Value;
        var collector=binding.Body.CollectionDrone;
        var navigation=ship.Navigation is {Status:"active"} nav?world.Ships.FirstOrDefault(s=>s.Id==nav.Request.TargetId):null;
        var chasing=collector is null&&navigation is not null&&(navigation.Position-ship.Position).Length()>binding.Body.EntityChaseMaxDistanceMeters
            &&!effects.Any(e=>e.Channel==EffectChannel.MwdInhibit);
        var values=new Dictionary<string,double>{["maxSpeed"]=Read(collector is not null||chasing?37:508),["signatureRadius"]=Read(552),
            ["remoteRepairReceived"]=Read(2116),["energyWarfareReceived"]=Read(2045)};
        if(collector is null){values["mass"]=Read(4);values["inertiaModifier"]=Read(70);}
        if(binding.Experiment.DefenseCapacityPolicy==DefenseCapacitySystem.Policy){values["armorCapacity"]=Read(265);values["hullCapacity"]=Read(9);}
        foreach(var channel in RechargeTimingSystem.Channels)values[RechargeTimingSystem.Attribute(channel)!]=RechargeTimingSystem.NativeValue(Read(RechargeTimingSystem.NativeAttribute(channel)),channel);
        foreach(var sensor in SensorStrength.Bindings)values[sensor.Name]=Read(sensor.Attribute);
        foreach(var defense in NativeDefenseGraph.Bindings(ship))values[defense.AttributeName]=Read(defense.AttributeId);
        if(collector is not null)return new(evaluator.Traces(),values,new());
        if(binding.Body.RepairDrone is {} utility){var action=new Dictionary<string,double>{["repairAmount"]=Read(NativeRepairDrone.AmountAttribute(utility.Layer)),["cycle"]=Read(73)/1000,["range"]=Read(54),["capacitorCost"]=Read(6)};return new(evaluator.Traces(),values,action);}
        if(binding.Body.EwarDrone is {} ewar)return new(evaluator.Traces(),values,new(){["cycle"]=Read(73)/1000,["range"]=Read(54),["capacitorCost"]=ewar.ExperimentalCostGJ}){Effects=NativeEwarDrone.Payloads(ewar,Read)};
        if(binding.Body.EcmEnergyDrone is {} special)return new(evaluator.Traces(),values,new(){["cycle"]=Read(NativeEcmEnergyDrone.CycleAttribute(special.EffectId))/1000,["range"]=Read(NativeEcmEnergyDrone.RangeAttribute(special.EffectId)),["capacitorCost"]=0}){Effects=NativeEcmEnergyDrone.Effects(special,Read),Energy=NativeEcmEnergyDrone.Energy(special,Read)};
        var damage=new[]{114,116,117,118}.Sum(Read)*Read(64);
        var attack=new Dictionary<string,double>{["damage"]=damage,["cycle"]=Read(51)/1000,["range"]=Read(54),["turretTracking"]=Read(160),["turretFalloff"]=Read(158)};
        return new(evaluator.Traces(),values,attack);
    }
    public static void Apply(AttributeDocument graph,ShipState ship,NativeDroneQuery input){
        var target=graph.Objects.Single(o=>o.Id=="target");var attack=ship.Abilities.Count==0?null:graph.Objects.Single(o=>o.Id=="ability."+ship.Abilities.Single().Id);
        foreach(var (name,value) in input.Ship){if(!target.Attributes.TryGetValue(name,out var previous))continue;target.Attributes[name]=new(previous.Unit,new(){Value=value,Unit=previous.Unit});}
        foreach(var (name,value) in input.Attack){var previous=attack!.Attributes[name];attack.Attributes[name]=new(previous.Unit,new(){Value=value,Unit=previous.Unit});}
    }
    public static void Validate(WorldState world){
        foreach(var (id,binding) in world.NativeDrones){
            ValidatePolicy(binding.Experiment);var ship=world.Ships.Single(s=>s.Id==id);var body=binding.Body;var drone=ship.Drone;
            if(new object?[]{body.Combat,body.RepairDrone,body.EwarDrone,body.EcmEnergyDrone,body.CollectionDrone}.Count(x=>x is not null)!=1||drone is null||ship.Fighter is not null||world.FittingGraphs.ContainsKey(id)||!world.FittingGraphs.TryGetValue(drone.Settings.OwnerId,out var owner)
                ||Wire.Hash(owner.Snapshot)!=Wire.Hash(binding.Snapshot)
                ||body.GraphItemId!="drone."+body.InstanceId||ship.Modes.Count!=0||ship.Targeting is not null||ship.Abilities.Count!=(body.CollectionDrone is null?1:0)||body.CollectionDrone is null&&ship.Abilities[0].Id!=(body.EcmEnergyDrone is {} special?NativeEcmEnergyDrone.AbilityId(special.EffectId):body.EwarDrone is not null?"ewar":body.RepairDrone is null?"attack":"repair"))
                throw new EngineException("NATIVE_DRONE_BINDING","Native drones require their carrier graph and sole source-bound action.");
            ValidateCarrierTransitions(owner);
            var graph=binding.Snapshot.EvaluateBase(binding.Snapshot.Source);double Read(int a)=>new DogmaEvaluator(binding.Snapshot.Graph).Evaluate(body.GraphItemId,a).Value;
            var ownerShip=world.Ships.Single(s=>s.Id==drone.Settings.OwnerId);var bay=ownerShip.DroneBay;
            if(ownerShip.Abilities.Any(a=>a.CycleMode is {} mode&&mode.DroneDefenseCapacityPolicy!=binding.Experiment.DefenseCapacityPolicy))
                throw new EngineException("NATIVE_DRONE_BINDING","Mode and drone capacity policies differ.");
            if(bay is null||bay.CapacityCubicMeters!=graph["ship/283"].Value||bay.BandwidthMegabits!=graph["ship/1271"].Value||bay.MaximumActive!=graph["pilot/352"].Value||bay.ControlRangeMeters!=graph["pilot/458"].Value
                ||bay.DockRangeMeters!=binding.Experiment.DockRangeMeters||bay.DockRelativeSpeedMetersPerSecond!=binding.Experiment.DockRelativeSpeedMetersPerSecond
                ||drone.Settings.VolumeCubicMeters!=Read(161)||drone.Settings.BandwidthMegabits!=Read(1272)
                ||ship.MaxSpeed!=Read(37)||ship.SignatureRadiusMeters!=Read(552)||ship.PhysicalMotion?.MassKilograms!=(body.CollectionDrone is null?Read(4):(double?)null)||ship.PhysicalMotion?.InertiaModifier!=(body.CollectionDrone is null?Read(70):(double?)null)
                ||ship.BaseLockRange!=binding.Experiment.AcquisitionRangeMeters||ship.BaseLockDurationSeconds!=binding.Experiment.LockDurationSeconds
                ||body.EntityChaseMaxDistanceMeters!=(body.CollectionDrone is null?Read(665):(double?)null)||body.EntityAttackRangeMeters!=(body.RepairDrone is null&&body.CollectionDrone is null?Read(247):(double?)null)||body.EntityFlyRangeMeters!=(body.CollectionDrone is null?Read(416):(double?)null)||body.ProximityRangeMeters!=Read(154)
                ||ship.ShieldRecharge?.Definition.Capacity!=Read(263)||ship.ShieldRecharge.Definition.RechargeSeconds!=Read(479)/1000
                ||ship.CapacitorRecharge?.Definition.Capacity!=Read(482)||ship.CapacitorRecharge.Definition.RechargeSeconds!=Read(55)/1000)
                throw new EngineException("NATIVE_DRONE_BINDING","Flattened carrier/drone parameters differ from the retained graph.");
            if(body.CollectionDrone is not null)NativeCollectionDrone.Validate(binding,ship,Read);
            else if(body.RepairDrone is not null)NativeRepairDrone.Validate(binding,ship,Read);
            else if(body.EwarDrone is not null)NativeEwarDrone.Validate(binding,ship,Read);
            else if(body.EcmEnergyDrone is not null)NativeEcmEnergyDrone.Validate(binding,ship,Read);
            else{
            if(binding.Snapshot.Graph.Items.Single(i=>i.Id==body.GraphItemId).GroupId!=100)throw new EngineException("NATIVE_DRONE_BINDING","Conventional attack requires a combat drone source.");
            var a=ship.Abilities[0];
            if(a.Mechanism!="direct"||a.Effects.Count!=0||a.AmmoPerActivation!=0||a.CapacitorCost!=0||a.ReloadSettings is not null||a.SpoolSettings is not null||a.Turret is null||a.Turret.Tracking!=Read(160)||a.Turret.SignatureResolutionMeters!=Read(620)||a.Turret.FalloffMeters!=Read(158)||a.Range!=Read(54)
                ||a.CycleUs!=checked((long)Math.Round(Read(51)*1000))||Math.Abs(a.Damage-new[]{114,116,117,118}.Sum(Read)*Read(64))>1e-9)throw new EngineException("NATIVE_DRONE_BINDING","Drone attack baseline differs from graph.");
            var components=DamageVector.From(a.Damage,a.DamageProfile!);foreach(var p in new[]{(components.Em,114),(components.Explosive,116),(components.Kinetic,117),(components.Thermal,118)})if(Math.Abs(p.Item1-Read(p.Item2)*Read(64))>1e-9)throw new EngineException("NATIVE_DRONE_BINDING","Drone damage mix differs.");
            }
            foreach(var row in ShipMetrics.DefenseAttributes){var layer=ship.Defense!.Layers.Single(l=>l.Name==row.Name);if(layer.Capacity!=Read(row.Hp)||layer.Resonances!=new DamageVector(Read(row.Em),Read(row.Explosive),Read(row.Kinetic),Read(row.Thermal)))throw new EngineException("NATIVE_DRONE_BINDING","Drone defense differs.");}
            var offensive=Read(872)==0;
            if(ship.SensorStrengths!=SensorStrength.Read(Read)||ship.EcmReceiver!=new EcmReceiver(offensive,Read(2253))||ship.SensorBoostReceiver!=new SensorBoostReceiver(offensive,Read(2135))||ship.SensorDampeningReceiver!=new SensorDampeningReceiver(offensive,Read(2112))
                ||ship.RemoteAssistance!=new RemoteAssistanceSettings(Read(854)==0,Read(2116))||ship.EnergyWarfareMultiplier!=Read(2045))throw new EngineException("NATIVE_DRONE_BINDING","Drone receivers differ from graph.");
            foreach(var channel in new[]{EffectChannel.MaxSpeed,EffectChannel.SignatureRadius}.Concat(EveDisruption.ReceiverChannels)){
                var attribute=channel==EffectChannel.MaxSpeed?2115:channel==EffectChannel.SignatureRadius?2114:2113;
                if(ship.EffectResistances.GetValueOrDefault(channel)!=1-Read(attribute)||ship.EffectImmunities.Contains(channel)==offensive)throw new EngineException("NATIVE_DRONE_BINDING","Drone effect admission differs from graph.");
            }
        }
    }
}
