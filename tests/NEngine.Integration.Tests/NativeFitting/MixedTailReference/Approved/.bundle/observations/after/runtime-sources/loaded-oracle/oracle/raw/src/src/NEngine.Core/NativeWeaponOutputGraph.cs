using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeWeaponOutput(double Damage,long CycleUs,DamageVector Components);
public static class NativeWeaponOutputGraph
{
    public static IEnumerable<AbilityState> Weapons(ShipState ship)=>ship.Abilities.Where(a=>a.Turret is not null||a.Mechanism=="missile"||NativeVorton.Is(a));
    public static NativeWeaponOutput Read(AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        double Value(string item,int id,int unit){
            var key=item+"/"+id;
            if(!traces.TryGetValue(key,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)
                throw new EngineException("NATIVE_WEAPON_OUTPUT","Missing or invalid native weapon output: "+key);
            return t.Value;
        }
        var module="module."+ability.Id;var charge="charge."+ability.Id;
        var multiplier=ability.Turret is null&&!NativeVorton.Is(ability)?1:Value(module,64,104);
        var components=new DamageVector(Value(charge,114,113),Value(charge,116,113),Value(charge,117,113),Value(charge,118,113)).Scale(multiplier);
        components.Validate();var cycle=checked((long)Math.Round(Value(module,51,101)*1000));
        if(cycle<1000)throw new EngineException("NATIVE_WEAPON_OUTPUT","Weapon cycle must be at least one millisecond.");
        // These channels change magnitude uniformly; changing the damage mix requires an explicit charge transition.
        if(components.Total>0){
            var expected=DamageVector.From(components.Total,ability.DamageProfile??throw new EngineException("NATIVE_WEAPON_OUTPUT","Typed native weapon required."));
            foreach(var pair in new[]{(components.Em,expected.Em),(components.Explosive,expected.Explosive),(components.Kinetic,expected.Kinetic),(components.Thermal,expected.Thermal)})
                if(Math.Abs(pair.Item1-pair.Item2)>1e-9*Math.Max(1,components.Total))throw new EngineException("NATIVE_WEAPON_OUTPUT","Dynamic damage composition needs a charge transition adapter.");
        }
        return new(components.Total,cycle,components);
    }
    public static void Validate(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        foreach(var ability in Weapons(ship)){
            var output=Read(ability,traces);
            if(ability.Mechanism=="missile"&&(!traces.TryGetValue("charge."+ability.Id+"/552",out var signature)||signature.UnitId!=1||signature.Value<=0||ability.MissileSignatureRadiusMeters!=signature.Value))throw new EngineException("NATIVE_WEAPON_OUTPUT","Missile signature differs from retained native source.");
            if(Math.Abs(output.Damage-ability.Damage)>1e-9*Math.Max(1,ability.Damage)||output.CycleUs!=ability.CycleUs)
                throw new EngineException("NATIVE_WEAPON_OUTPUT","Damage or cycle baseline differs from retained native graph: "+ability.Id);
        }
    }
    public static void Evaluate(ShipState ship,DogmaEvaluator evaluator){
        foreach(var ability in Weapons(ship)){
            evaluator.Evaluate("module."+ability.Id,51);
            if(ability.Turret is not null||NativeVorton.Is(ability))evaluator.Evaluate("module."+ability.Id,64);
            foreach(var id in new[]{114,116,117,118})evaluator.Evaluate("charge."+ability.Id,id);
        }
    }
    public static void Overlay(DogmaGraph graph,ShipState ship,IReadOnlyList<EffectState> effects,IReadOnlyDictionary<string,RangedEffectApplication?> ranges){
        foreach(var effect in effects.Where(e=>e.Channel is EffectChannel.TurretDamage or EffectChannel.TurretCycle or EffectChannel.MissileDamage or EffectChannel.MissileCycle))
        foreach(var ability in Weapons(ship).Where(a=>EffectSystem.WeaponEligible(effect.Channel,a))){
            var id="external."+effect.Id+".output."+ability.Id;
            DogmaRuntimeSource.AddPercent(graph,id,ranges[effect.Id]?.EffectivePercent??effect.Percent,"synthetic_weapon_output_percent");
            var attributes=effect.Channel==EffectChannel.MissileDamage?new[]{114,116,117,118}:new[]{effect.Channel==EffectChannel.TurretDamage?64:51};
            var target=(effect.Channel==EffectChannel.MissileDamage?"charge.":"module.")+ability.Id;
            foreach(var attribute in attributes)graph.Modifiers.Add(new(id+"."+attribute,id,DogmaRuntimeSource.PercentAttribute,target,attribute,6,effect.StackingGroup is not null,0,effect.StackingGroup??"default"));
        }
    }
}
