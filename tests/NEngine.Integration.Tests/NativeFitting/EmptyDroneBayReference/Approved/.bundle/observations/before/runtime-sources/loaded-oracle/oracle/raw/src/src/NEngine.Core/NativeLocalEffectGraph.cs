using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeModuleEffects
{
    public static bool Manages(NativeMotionBinding native,string id)=>NativeReactiveArmor.Manages(native,id)||NativePhenomena.Manages(native,id)||NativeBurstProjector.Manages(native,id)||native.CommandBursts.ContainsKey(id)||NativeFocusedInterdiction.Manages(native,id)||NativeInterdictionEmitter.Manages(native,id)||NativeNullifier.Manages(native,id)||WarpStabilizer.Manages(native,id)||NativeWarpDisruptionGraph.Manages(native,id)||NativeEwarGraph.Manages(native,id)||NativeLocalEffectGraph.Manages(native,id);
    public static NativeEffectOutput Read(NativeMotionBinding native,AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        native=NativeHicModeVariants.ForAbility(native,ability);
        return NativeReactiveArmor.Manages(native,ability.Id)?NativeReactiveArmor.Read(native,ability,traces):NativePhenomena.Manages(native,ability.Id)?NativePhenomena.Read(ability,traces):NativeBurstProjector.Manages(native,ability.Id)?NativeBurstProjector.Read(native,ability,traces):native.CommandBursts.ContainsKey(ability.Id)?NativeCommandBurst.Read(native,ability,traces):NativeFocusedInterdiction.Manages(native,ability.Id)?NativeFocusedInterdiction.Read(native,ability,traces):NativeInterdictionEmitter.Manages(native,ability.Id)?NativeInterdictionEmitter.Read(native,ability,traces):NativeNullifier.Manages(native,ability.Id)?NativeNullifier.Read(native,ability,traces):WarpStabilizer.Manages(native,ability.Id)?WarpStabilizer.Read(native,ability,traces):NativeWarpDisruptionGraph.Manages(native,ability.Id)?NativeWarpDisruptionGraph.Read(native,ability,traces):NativeLocalEffectGraph.Manages(native,ability.Id)?NativeLocalEffectGraph.Read(native,ability,traces):NativeEwarGraph.Read(native,ability,traces);
    }
}

/// <summary>Intrinsic local sensor, computer and defense source parameters, sampled at payment.</summary>
public static class NativeLocalEffectGraph
{
    public static bool Recognized(int effect)=>effect is 2670 or EveEmergencyHullEnergizer.EffectId or EveBreachControl.EffectId||EveWeaponComputer.Recognized(effect)||EveHardenerAdapter.Recognized(effect);
    public static bool Manages(NativeMotionBinding native,string id)=>native.ActivationCosts.TryGetValue(id,out var b)&&Recognized(b.EffectId);
    static (EffectChannel Channel,int Attribute,int Unit)[] Channels(int effect)=>effect==EveBreachControl.EffectId?[(EffectChannel.BreacherReceived,6257,105)]:effect==EveEmergencyHullEnergizer.EffectId?NativeEmergencyHull.Channels.Select(m=>(m.Channel,m.Attribute,108)).ToArray():EveWeaponComputer.Recognized(effect)?EveWeaponComputer.Mappings(effect).Select(m=>(m.Channel,m.Source,m.Unit)).ToArray():effect==2670?EveLocalSensorBoost.Mappings.Select(m=>(m.Channel,m.Source,105)).ToArray():
        (effect==5230?new[]{EffectChannel.ShieldEm,EffectChannel.ShieldExplosive,EffectChannel.ShieldKinetic,EffectChannel.ShieldThermal}:new[]{EffectChannel.ArmorEm,EffectChannel.ArmorExplosive,EffectChannel.ArmorKinetic,EffectChannel.ArmorThermal})
        .Select((c,i)=>(c,984+i,i==2?105:124)).ToArray();
    public static void Evaluate(NativeMotionBinding native,DogmaEvaluator evaluator){
        foreach(var (id,b) in native.ActivationCosts.Where(p=>Recognized(p.Value.EffectId)))
            foreach(var attribute in Channels(b.EffectId).Select(c=>c.Attribute).Append(73))evaluator.Evaluate("module."+id,attribute);
    }
    public static NativeEffectOutput Read(NativeMotionBinding native,AbilityState a,IReadOnlyDictionary<string,DogmaTrace> traces){
        var kind=native.ActivationCosts[a.Id].EffectId;var sensor=kind==2670;var computer=EveWeaponComputer.Recognized(kind);
        double Value(int id,int unit){if(!traces.TryGetValue("module."+a.Id+"/"+id,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("NATIVE_LOCAL_EFFECT_BINDING","Explicit native local effect attribute and unit required.");return t.Value;}
        var ms=Value(73,101);if(ms is <1 or >3600000)throw new EngineException("NATIVE_LOCAL_EFFECT_CYCLE","Bounded local paid cycle required.");
        var strengths=Channels(kind).ToDictionary(c=>c.Channel,c=>kind==EveEmergencyHullEnergizer.EffectId?(Value(c.Attribute,c.Unit)-1)*100:Value(c.Attribute,c.Unit));
        if(strengths.Values.Any(v=>computer?v is < -100 or >1000:sensor?v is <0 or >1000:v is < -100 or >0)||a.Mechanism!="selfEffect"||a.Range!=0||a.Effects.Count==0
            ||a.Effects.Any(p=>!strengths.ContainsKey(p.Channel)||p.LocalSensorBoost!=sensor||p.LocalWeaponBoost!=computer||p.DurationMode!="paid_cycle"||p.Chance!=1||p.StackingGroup!="default"||p.MaintainRange||p.Propulsion is not null||p.Ecm is not null||p.FalloffMeters is not null||p.RemoteSensorBoost||p.SensorDampening))
            throw new EngineException("NATIVE_LOCAL_EFFECT_BINDING","Intrinsic paid local sensor, weapon computer or conventional hardener payload required.");
        return new(checked((long)Math.Round(ms*1000)),0,a.Effects.Select(p=>p with{Percent=strengths[p.Channel]}).ToArray());
    }
    public static void Validate(NativeMotionBinding native,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        foreach(var a in ship.Abilities.Where(a=>Manages(native,a.Id))){
            var kind=native.ActivationCosts[a.Id].EffectId;var module=native.Snapshot.Graph.Items.Single(i=>i.Id=="module."+a.Id);var expectedGroup=kind is EveEmergencyHullEnergizer.EffectId or EveBreachControl.EffectId?60:kind==4559?213:kind==6135?1396:kind==2670?212:kind==5230?77:328;
            if(module.CategoryId!=7||module.GroupId!=expectedGroup||!module.Online||module.Overheated||native.Snapshot.Graph.Modifiers.Any(m=>m.SourceId==module.Id&&m.EffectId==kind))throw new EngineException("NATIVE_LOCAL_EFFECT_BINDING","Inactive cold native local module required.");
            var p=Read(native,a,traces);if(p.CycleUs!=a.CycleUs||Wire.Hash(p.Effects)!=Wire.Hash(a.Effects)||kind==EveBreachControl.EffectId&&a.Effects.Count!=1||!EveWeaponComputer.Recognized(kind)&&kind is not (2670 or EveBreachControl.EffectId)&&a.Effects.Count!=4||EveWeaponComputer.Recognized(kind)&&!a.Effects.Select(e=>e.Channel).Order().SequenceEqual(Channels(kind).Select(c=>c.Channel).Order()))throw new EngineException("NATIVE_LOCAL_EFFECT_BINDING","Baseline local effects differ from retained graph.");
        }
    }
    public static void ValidateHistory(WorldState world){
        foreach(var ship in world.Ships){
            if(!world.FittingGraphs.TryGetValue(ship.Id,out var native))continue;
            foreach(var a in ship.Abilities.Where(a=>native.ActivationCosts.TryGetValue(a.Id,out var cost)&&(EveHardenerAdapter.Recognized(cost.EffectId)||cost.EffectId==EveEmergencyHullEnergizer.EffectId))){
                // The generic synthetic immunity contract can suppress a declared channel even on a self effect.
                var expected=a.Effects.Where(p=>!ship.EffectImmunities.Contains(p.Channel)).Select(p=>p.RuleId).Order(StringComparer.Ordinal).ToArray();
                var groups=world.Effects.Where(e=>e.SourceId==ship.Id&&e.AbilityId==a.Id).GroupBy(e=>e.ActivationOrdinal).OrderBy(g=>g.Key).ToArray();
                if(groups.LongLength!=(expected.Length==0?0:a.Activations)||groups.Where((g,i)=>g.Key!=i+1).Any())throw new EngineException("LOCAL_HARDENER_HISTORY","Every paid native hardener cycle requires its complete admitted channel group.");
                long previousTime=-1,previousCause=0;
                foreach(var group in groups){var first=group.First();
                    if(!long.TryParse(first.CauseId,out var cause)||cause<=previousCause||first.StartedAtUs<previousTime||group.Count()!=expected.Length
                        ||!group.Select(e=>e.RuleId).Order(StringComparer.Ordinal).SequenceEqual(expected)
                        ||group.Any(e=>e.TargetId!=ship.Id||e.StartedAtUs!=first.StartedAtUs||e.ExpiresAtUs!=first.ExpiresAtUs||e.CauseId!=first.CauseId||e.Status!=first.Status||e.EndedAtUs!=first.EndedAtUs||e.EndReason!=first.EndReason))
                        throw new EngineException("LOCAL_HARDENER_HISTORY","Native hardener channels must retain an ordered, complete and shared paid lifecycle.");
                    previousTime=first.StartedAtUs;previousCause=cause;
                }
            }
        }
    }
}
