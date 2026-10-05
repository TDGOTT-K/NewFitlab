using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveDroneBattle
{
    public static void Add(SdeStore store,Scenario scenario,string ownerId,EveFitRequest fit,NativeDroneExperiment policy){
        NativeDroneRuntime.ValidatePolicy(policy);var input=EveDroneInputs.Compile(store,fit,policy.UtilityPolicy,policy.CollectionExperiment);var index=scenario.Ships.FindIndex(s=>s.Id==ownerId);var owner=scenario.Ships[index];
        scenario.Ships[index]=owner with{DroneBay=new(input.Bay.CapacityCubicMeters,input.Bay.BandwidthMegabitsPerSecond,input.Bay.MaximumActive,input.Bay.ControlRangeMeters,policy.DockRangeMeters,policy.DockRelativeSpeedMetersPerSecond){
            UnavailableInventory=input.UnavailableInventory.Select(d=>new StoredDroneDefinition(ownerId+".drone."+d.InstanceId,d.InstanceId,d.TypeId,d.VolumeCubicMeters,d.BandwidthMegabitsPerSecond)).ToList()}};
        foreach(var body in input.Drones){
            var id=ownerId+".drone."+body.InstanceId;Fitting.FittingCompiler.CheckId(id);var d=body.Combat;var item=body.GraphItemId;var evaluator=new DogmaEvaluator(input.Snapshot.Graph);
            double Read(int attribute)=>evaluator.Evaluate(item,attribute).Value;
            var attrs=new AttributeObject{Id=id,Kind="drone"};
            string Value(string name,double n,string unit){attrs.Attributes.Add(name,new(unit,new(){Value=n,Unit=unit}));return id+"/"+name;}
            var provenance=new DefenseProvenance(input.Source.BuildNumber,input.Source.ArchiveSha256,input.FitHash,EveFitting.RuleVersion);
            var defense=new LayeredDefense(LayeredDamage.RuleVersion,(d?.Defense.Layers??body.RepairDrone?.DefenseLayers??body.EwarDrone?.DefenseLayers??body.EcmEnergyDrone?.DefenseLayers??body.CollectionDrone!.DefenseLayers).Select(l=>new DefenseLayer(l.Layer,l.Hitpoints,l.Hitpoints,new(l.Resonances["em"],l.Resonances["explosive"],l.Resonances["kinetic"],l.Resonances["thermal"]))).ToList(),provenance);
            var offensive=Read(872)==0;var resistance=new Dictionary<EffectChannel,string>{[EffectChannel.MaxSpeed]=Value("webResistance",1-Read(2115),"scalar"),[EffectChannel.SignatureRadius]=Value("painterResistance",1-Read(2114),"scalar")};
            var immunities=new List<EffectChannel>();if(!offensive)immunities.AddRange([EffectChannel.MaxSpeed,EffectChannel.SignatureRadius]);
            foreach(var channel in EveDisruption.ReceiverChannels){resistance.Add(channel,Value("resistance."+channel,1-Read(2113),"scalar"));if(!offensive)immunities.Add(channel);}
            var attack=body.CollectionDrone is not null?null:body.EcmEnergyDrone is {} special?NativeEcmEnergyDrone.Build(special,Value):body.EwarDrone is {} ew?new AbilityDefinition{Id="ewar",Mechanism="effect",Ammo=0,AmmoPerActivation=0,
                Stats=new(){["cycle"]=Value("cycle",ew.CycleUs/1e6,"s"),["range"]=Value("optimal",ew.RangeMeters,"m"),["capacitorCost"]=Value("experimentalCost",ew.ExperimentalCostGJ,"gj")},
                Effects=NativeEwarDrone.Payloads(ew,Read).Select(e=>new EffectDefinition{Id=e.RuleId,Channel=e.Channel,SensorDampening=e.SensorDampening,DurationRef=id+"/cycle",MaintainRange=true,StackingGroup=e.StackingGroup,ChanceRef=Value(e.RuleId+".chance",1,"scalar"),PercentRef=Value(e.RuleId+".strength",e.Percent,"scalar")}).ToList()}:d is null?new AbilityDefinition{Id="repair",Mechanism="repair",Ammo=0,AmmoPerActivation=0,
                Stats=new(){["cycle"]=Value("cycle",body.RepairDrone!.CycleUs/1e6,"s"),["range"]=Value("optimal",body.RepairDrone.RangeMeters,"m"),["capacitorCost"]=Value("repairCost",body.RepairDrone.CostGJ,"gj")},
                Repair=new(body.RepairDrone.Layer,"remote",body.RepairDrone.Layer=="shield"?"start":"end",Value("repairAmount",body.RepairDrone.Amount,"hp"),"completion",Value("repairFalloff",0,"m"))}:new AbilityDefinition{Id="attack",Mechanism="direct",Ammo=0,AmmoPerActivation=0,DamageProfile=new(d.Components["em"],d.Components["explosive"],d.Components["kinetic"],d.Components["thermal"]),
                Stats=new(){["damage"]=Value("damage",d.VolleyDamage,"hp"),["cycle"]=Value("cycle",d.CycleSeconds,"s"),["range"]=Value("optimal",d.Turret.OptimalMeters,"m"),["capacitorCost"]=Value("attackCost",0,"gj")},
                Turret=new(Value("tracking",d.Turret.Settings.Tracking,"scalar"),Value("resolution",d.Turret.Settings.SignatureResolutionMeters,"m"),Value("falloff",d.Turret.Settings.FalloffMeters,"m"))};
            scenario.Attributes.Objects.Add(attrs);
            scenario.Ships.Add(new(){Id=id,Team=owner.Team,Position=owner.Position,Velocity=Vec3.Zero,Drone=new(ownerId,d?.VolumeCubicMeters??body.RepairDrone?.VolumeCubicMeters??body.EwarDrone?.VolumeCubicMeters??body.EcmEnergyDrone?.VolumeCubicMeters??Read(161),d?.BandwidthMegabitsPerSecond??body.RepairDrone?.BandwidthMegabitsPerSecond??body.EwarDrone?.BandwidthMegabitsPerSecond??body.EcmEnergyDrone?.BandwidthMegabitsPerSecond??Read(1272)),
                NativeDrone=new(input.Snapshot,body,policy),Defense=defense,CapacitorRef=Value("capacitor",body.CapacitorCapacity,"gj"),
                ShieldRecharge=new(body.ShieldCapacity,body.ShieldRechargeSeconds,provenance),CapacitorRecharge=new(body.CapacitorCapacity,body.CapacitorRechargeSeconds,provenance),
                MaxSpeedRef=Value("maximumSpeed",d?.MaximumSpeedMetersPerSecond??body.RepairDrone?.MaximumSpeedMetersPerSecond??body.EwarDrone?.MaximumSpeedMetersPerSecond??body.EcmEnergyDrone?.MaximumSpeedMetersPerSecond??Read(37),"m/s"),PhysicalMotion=body.CollectionDrone is not null?null:new(Value("mass",body.MassKilograms!.Value,"kg"),Value("inertia",body.InertiaModifier!.Value,"scalar")),
                SignatureRadiusRef=Value("signature",d?.SignatureRadiusMeters??body.RepairDrone?.SignatureRadiusMeters??body.EwarDrone?.SignatureRadiusMeters??body.EcmEnergyDrone?.SignatureRadiusMeters??Read(552),"m"),LockRangeRef=Value("acquisition",policy.AcquisitionRangeMeters,"m"),LockDurationRef=Value("lockDuration",policy.LockDurationSeconds,"s"),
                SensorStrengths=SensorStrength.Read(Read),EcmReceiver=new(offensive,Read(2253)),SensorBoostReceiver=new(offensive,Read(2135)),SensorDampeningReceiver=new(offensive,Read(2112)),
                EnergyWarfareMultiplier=Read(2045),RemoteAssistance=new(Read(854)==0,Read(2116)),EffectResistanceRefs=resistance,EffectImmunities=immunities,Abilities=attack is null?[]:[attack]});
        }
    }
}
