using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeCloakBinding(string Policy,Dictionary<string,EveCloakingInput> Inputs);
public sealed record CloakRuntime(CloakingSettings Settings,CloakingState State);
public sealed record CloakContact(string Id,Vec3 Position,string Kind);
public sealed record NativeCloakTransition(long Sequence,long TimeUs,string ShipId,string ModuleId,string Cause,Intent? Intent,
    CloakingActivationFacts? Facts,CloakingState Before,CloakingState After,Vec3 Position,CloakContact? Contact);

public static class NativeCloaking
{
    public const string Policy="native-module-cloak-point-contacts-100ms-v1";
    public static NativeCloakBinding? Compile(SdeStore store,EveFitRequest fit,string? policy){
        if(policy is null)return null;
        if(policy!=Policy)throw new EngineException("NATIVE_CLOAK_POLICY","Explicit point-contact and boundary timing experiment required.");
        var modules=fit.Items.Where(i=>SdeCompiler.Integer(store.Read("types",i.TypeId),"groupID")==330).ToArray();
        if(modules.Length==0)throw new EngineException("NATIVE_CLOAK_INPUT","Cloaking policy requires at least one fitted device.");
        return new(policy,modules.ToDictionary(m=>m.Id,m=>EveCloaking.Compile(store,fit,m.Id),StringComparer.Ordinal));
    }
    public static bool Hidden(ShipState ship)=>ship.Cloaks.Values.Any(c=>c.State.Cloaked);
    // Fixed fitting restriction, separate from transient mode and post-shot prohibitions.
    // The declarative graph already selects fitted/online effects; no module-family allowlist.
    public static bool FittedProhibition(WorldState world,string shipId){
        if(!world.FittingGraphs.TryGetValue(shipId,out var binding))return false;
        var graph=binding.Snapshot.Graph;
        if(!graph.Definitions.ContainsKey(2454))return false; // No registered restriction input in this graph.
        var trace=new DogmaEvaluator(graph).Evaluate("ship",2454);
        if(trace.UnitId!=137||!double.IsFinite(trace.Value))
            throw new EngineException("CLOAK_FITTED_INPUT","Finite sourced disallowCloaking flag required.");
        return trace.Value!=0;
    }
    public static bool TransitCommand(ShipState ship,Intent intent)=>ship.SpatialPresence=="inTransit"&&intent.Kind is "ActivateAbility" or "DeactivateAbility"
        &&intent.AbilityId is string id&&ship.Cloaks.TryGetValue(id,out var c)&&c.Settings.WarpAllowed;
    public static ShipState Historical(WorldState world,ShipState ship,long sequence)=>ship.Cloaks.Count==0?ship:ship with{
        Cloaks=ship.Cloaks.ToDictionary(p=>p.Key,p=>p.Value with{State=world.CloakHistory.LastOrDefault(r=>r.ShipId==ship.Id&&r.ModuleId==p.Key&&r.Sequence<sequence)?.After??new CloakingState()})};
    public static void Initialize(NativeMotionBinding? binding,ShipState ship){
        if(binding?.Cloaking is not {} b)return;
        if(b.Policy!=Policy||b.Inputs is null||b.Inputs.Count==0||b.Inputs.Values.Any(i=>i is null||i.Settings is null||i.Inputs is null)||ship.Drone is not null||ship.Fighter is not null)
            throw new EngineException("NATIVE_CLOAK_BINDING","Native ship cloak binding required.");
        var graph=binding.Snapshot.Graph;var modules=graph.Items.Where(i=>i.CategoryId==7&&i.GroupId==330).ToArray();
        if(!b.Inputs.Keys.Order().SequenceEqual(modules.Select(m=>m.Id[7..]).Order()))throw new EngineException("NATIVE_CLOAK_BINDING","Every fitted cloak must retain its source input.");
        var evaluator=new DogmaEvaluator(graph);
        foreach(var (id,input) in b.Inputs){
            var node=modules.Single(m=>m.Id=="module."+id);var settings=input.Settings;
            Cloaking.Validate(settings);
            double Read(int attr)=>evaluator.Evaluate(node.Id,attr).Value;
            var warp=node.Attributes.ContainsKey(1870);
            if(input.Source!=binding.Snapshot.Source||input.FitHash!=binding.Snapshot.FitHash||input.ModuleId!=id||input.TypeId!=node.TypeId||input.Online!=node.Online||input.InstalledCloaks!=modules.Length
                ||input.ActivationEffectId is not(607 or 5945 or 980)||(input.ActivationEffectId==980)!=warp
                ||settings.ModuleId!=id||settings.TypeId!=node.TypeId||settings.WarpAllowed!=warp||settings.VelocityMultiplier!=Read(306)||settings.TargetingDelaySeconds!=Read(560)/1000
                ||settings.ReactivationDelaySeconds!=Read(669)/1000||settings.StabilizationSeconds!=Read(3118)
                ||input.FittedScanResolutionMultiplier!=(warp?(double?)null:Read(565))
                ||!input.Inputs.Keys.Order().SequenceEqual((warp?new[]{306,560,669,3118}:new[]{306,560,565,669,3118}).Select(a=>node.Id+"/"+a).Order())
                ||input.Inputs.Any(p=>Wire.Hash(p.Value)!=Wire.Hash(evaluator.Evaluate(p.Key[..p.Key.LastIndexOf('/')],p.Value.AttributeId))))
                throw new EngineException("NATIVE_CLOAK_BINDING","Cloak inputs differ from the retained native fitting graph.");
            ship.Cloaks.Add(id,new(Wire.Clone(settings),new()));
        }
    }
    public static void Overlay(DogmaGraph graph,ShipState ship,NativeMotionBinding binding){
        foreach(var (id,c) in ship.Cloaks.Where(p=>p.Value.State.Cloaked))graph.Modifiers.Add(new("runtime.cloak."+id,"module."+id,306,"ship",37,4,false,binding.Cloaking!.Inputs[id].ActivationEffectId));
    }
    public static string? ActionFailure(ShipState ship,long now,CloakedAction action){
        if(NativeJumpCloaking.Protected(ship,now))return "JUMP_CLOAK_PROTECTED";
        foreach(var c in ship.Cloaks.Values)if(Cloaking.ActionFailure(c.Settings,c.State,now,action) is string reason)return reason;
        return null;
    }
    public static bool NonOffensive(AbilityState a)=>a.Mechanism!="transportDoomsday"&&!Mechanisms.IsDamage(a.Mechanism)&&(Mechanisms.SelfTargeted(a)||a.Repair is not null||a.Effects.All(e=>e.RemoteSensorBoost)&&a.Effects.Count>0);
    public static string? CommandFailure(ShipState ship,Intent intent,AbilityState? ability,long now){
        if(intent.Kind is "ActivateAbility" or "DeactivateAbility"&&intent.AbilityId is string id&&ship.Cloaks.ContainsKey(id))return null;
        CloakedAction? action=intent.Kind switch{
            "LockTarget"=>CloakedAction.LockTarget,"RequestWarp"=>CloakedAction.Warp,
            "ActivateAbility"=>ability is not null&&NonOffensive(ability)?CloakedAction.NonOffensiveModule:CloakedAction.OffensiveModule,
            "SetWeaponOverload" or "SetModuleOverload"=>CloakedAction.Overheat,
            "ReloadAbility" or "ChangeCharge" or "ChangeScript" or "ChangeCrystal"=>CloakedAction.Reload,
            "DeployObservatory" or "TransferAmmo" or "LoadAmmoCargo" or "UnloadAmmoCargo" or "LaunchDrone" or "LaunchFighter" or "RecallDrone" or "RecallFighter" or "ServiceFighter"=>CloakedAction.CargoTransfer,_=>null};
        return action is {} a?ActionFailure(ship,now,a):null;
    }
    public static CloakContact? Nearby(WorldState world,ShipState source){
        var candidates=world.Ships.Where(s=>s.Id!=source.Id&&DroneSystem.InSpace(s)&&!Hidden(s)&&!NativeJumpCloaking.Protected(s,world.TimeUs)).Select(s=>new CloakContact(s.Id,s.Position,s.EntityKind))
            .Concat(world.Missiles.Where(m=>m.Status=="inFlight").Select(m=>new CloakContact(m.Id,m.Position,"missile")))
            .Concat(world.Bombs.Where(b=>b.Status=="inFlight").Select(b=>new CloakContact(b.Id,b.Position,"bomb")));
        return candidates.Where(c=>(c.Position-source.Position).Length()<=2000).OrderBy(c=>c.Id,StringComparer.Ordinal).FirstOrDefault();
    }
    public static CloakingActivationFacts Facts(WorldState world,ShipState ship,string module,CloakContact? contact){
        var input=world.FittingGraphs[ship.Id].Cloaking!.Inputs[module];
        return new(input.Online&&!ModuleThermal.IsBurned(ship,module),DroneSystem.InSpace(ship)||ship.SpatialPresence=="inTransit"&&input.Settings.WarpAllowed,ship.Destroyed,input.InstalledCloaks,
            world.Ships.Any(s=>s.Id!=ship.Id&&DroneSystem.InSpace(s)&&s.Locks.TryGetValue(ship.Id,out var ready)&&ready<=world.TimeUs),NativeJumpCloaking.Protected(ship,world.TimeUs),CycleModeActions.CloakBlocker(world,ship.Id) is not null,contact?.Id);
    }
    public static void Validate(WorldState world,WorldState initial){
        if(world.CloakHistory is null||world.CloakHistory.Count>10000||world.CloakHistory.Any(r=>r is null)||world.Ships.Any(s=>s.Cloaks is null))throw new EngineException("CHECKPOINT_CLOAK","Bounded cloak containers required.");
        if(world.CloakHistory.Count==0&&initial.Ships.All(s=>s.Cloaks.Count==0)&&world.Ships.All(s=>s.Cloaks.Count==0))return;
        var expected=initial.Ships.ToDictionary(s=>s.Id,s=>Wire.Clone(s.Cloaks));long previous=0,lastTime=0;
        foreach(var r in world.CloakHistory){
            if(r.Sequence<=previous||r.Sequence>world.EventSequence||r.TimeUs<lastTime||r.TimeUs>world.TimeUs||!expected.TryGetValue(r.ShipId,out var entries)||!entries.TryGetValue(r.ModuleId,out var current)
                ||Wire.Hash(current.State)!=Wire.Hash(r.Before))throw new EngineException("CHECKPOINT_CLOAK","Invalid cloak history identity or ordering.");
            previous=r.Sequence;lastTime=r.TimeUs;WorldFactory.CheckVector(r.Position);CloakingTransition transition;
            if(r.Intent is {} intent){
                var team=world.Ships.Single(s=>s.Id==r.ShipId).Team;
                if(intent.EntityId!=r.ShipId||intent.AbilityId!=r.ModuleId||world.Commands.GetValueOrDefault(CommandIdentity.Key(team,intent.CommandId))!=Wire.Hash(intent)
                    ||intent.Kind!=(r.Cause=="activation"?"ActivateAbility":"DeactivateAbility")||r.Cause is not("activation" or "manual"))throw new EngineException("CHECKPOINT_CLOAK","Missing cloak command receipt.");
            }else if(r.Cause is "activation" or "manual")throw new EngineException("CHECKPOINT_CLOAK","Manual transitions require command receipts.");
            if(r.Cause=="activation"){
                if(FittedProhibition(initial,r.ShipId))
                    throw new EngineException("CHECKPOINT_CLOAK","Cloak activation contradicts the fixed fitting prohibition.");
                if(r.Facts is null||r.Contact is not null)throw new EngineException("CHECKPOINT_CLOAK","Successful cloak activation requires clear contact facts.");
                var binding=world.FittingGraphs[r.ShipId].Cloaking!.Inputs[r.ModuleId];
                if(r.Facts.InstalledCloaks!=binding.InstalledCloaks||r.Facts.Online!=binding.Online)throw new EngineException("CHECKPOINT_CLOAK","Activation facts differ from source.");
                if(CycleModeActions.CloakBlocker(NativeModeRuntime.Historical(world,r.Sequence),r.ShipId) is not null)
                    throw new EngineException("CHECKPOINT_CLOAK","Cloak activation occurred inside a sourced mode prohibition.");
                transition=Cloaking.Activate(current.Settings,current.State,r.TimeUs,r.Facts);
            }else{
                if(r.Cause=="proximity"){
                    if(r.Contact is null||r.Contact.Id==r.ShipId||(r.Contact.Position-r.Position).Length()>2000
                        ||!world.Ships.Any(s=>s.Id==r.Contact.Id&&s.EntityKind==r.Contact.Kind)&&!world.Missiles.Any(m=>m.Id==r.Contact.Id&&r.Contact.Kind=="missile")&&!world.Bombs.Any(b=>b.Id==r.Contact.Id&&r.Contact.Kind=="bomb"))throw new EngineException("CHECKPOINT_CLOAK","Invalid proximity geometry or entity.");
                    WorldFactory.CheckVector(r.Contact.Position);
                }else if(r.Cause=="decloaking_pulse"){
                    if(!world.ObservatoryPulses.Any(p=>p.Sequence<r.Sequence&&p.Pulse.TimeUs==r.TimeUs&&p.Attempts.Any(a=>a.ShipId==r.ShipId&&a.ModuleId==r.ModuleId&&a.Before==r.Before&&a.After==r.After&&a.Cause=="decloaking_pulse")))throw new EngineException("CHECKPOINT_CLOAK","Missing observatory pulse cause.");
                }else if(r.Cause=="environment"){
                    if(CycleModeActions.CloakBlocker(NativeModeRuntime.Historical(world,r.Sequence),r.ShipId) is null)
                        throw new EngineException("CHECKPOINT_CLOAK","Missing sourced mode decloaking cause.");
                }else if(r.Cause is not("manual" or "source_destroyed" or "module_offline"))throw new EngineException("CHECKPOINT_CLOAK","Unimplemented native decloaking cause.");
                transition=Cloaking.Deactivate(current.Settings,current.State,r.TimeUs,r.Cause);
            }
            if(!transition.Changed||transition.Rejection is not null||Wire.Hash(transition.State)!=Wire.Hash(r.After))throw new EngineException("CHECKPOINT_CLOAK","Transition does not reproduce state.");
            entries[r.ModuleId]=current with{State=r.After};
        }
        foreach(var ship in world.Ships){
            if(!expected.TryGetValue(ship.Id,out var expectedCloaks)||Wire.Hash(ship.Cloaks)!=Wire.Hash(expectedCloaks))throw new EngineException("CHECKPOINT_CLOAK","Current cloak differs from transition history.");
            foreach(var cloak in ship.Cloaks.Values)Cloaking.Validate(cloak.Settings,cloak.State,world.TimeUs);
            if(Hidden(ship)&&(FittedProhibition(initial,ship.Id)||ship.Destroyed||ship.Locks.Count>0||DroneSystem.InSpace(ship)&&Nearby(world,ship) is not null))throw new EngineException("CHECKPOINT_CLOAK","Hidden ship has incompatible live state.");
            if(ship.SpatialPresence=="inTransit"&&ship.Cloaks.Values.Any(c=>c.State.Cloaked&&!c.Settings.WarpAllowed))throw new EngineException("CHECKPOINT_CLOAK","Ordinary cloak cannot remain active during warp.");
        }
    }
}
