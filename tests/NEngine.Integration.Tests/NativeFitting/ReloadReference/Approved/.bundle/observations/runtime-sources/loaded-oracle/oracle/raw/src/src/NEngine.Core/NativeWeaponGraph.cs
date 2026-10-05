using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeWeaponAttribute(string AbilityId,EffectChannel Channel,string ItemId,int AttributeId,double Scale,double Baseline)
{
    public string Key=>ItemId+"/"+AttributeId;
}
public static class NativeWeaponGraph
{
    public static IReadOnlyList<NativeWeaponAttribute> Bindings(ShipState ship)
    {
        var result=new List<NativeWeaponAttribute>();
        foreach(var a in ship.Abilities){
            void Add(EffectChannel channel,string prefix,int attribute,double scale,double baseline)=>result.Add(new(a.Id,channel,prefix+a.Id,attribute,scale,baseline));
            if(a.Turret is {} turret){
                Add(EffectChannel.TurretTracking,"module.",160,1,turret.Tracking);
                Add(EffectChannel.TurretOptimal,"module.",54,1,a.Range);
                Add(EffectChannel.TurretFalloff,"module.",158,1,turret.FalloffMeters);
            }
            if(a.MissileApplication is {} missile){
                Add(EffectChannel.MissileExplosionRadius,"charge.",654,1,missile.ExplosionRadiusMeters);
                Add(EffectChannel.MissileExplosionVelocity,"charge.",653,1,missile.ExplosionVelocityMetersPerSecond);
            }
            if(a.Mechanism is "missile" or "breacherPod"){
                Add(EffectChannel.MissileFlightSpeed,"charge.",37,1,a.MissileSpeed);
                Add(EffectChannel.MissileFlightTime,"charge.",281,.001,a.FlightLifetimeUs/1e6);
            }
        }
        return result;
    }
    public static void Validate(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        foreach(var binding in Bindings(ship)){
            if(!traces.TryGetValue(binding.Key,out var trace))throw new EngineException("NATIVE_WEAPON_BINDING","Missing native weapon attribute: "+binding.Key);
            var value=trace.Value*binding.Scale;
            if(binding.Channel==EffectChannel.MissileFlightTime)value=Math.Round(value*1e6)/1e6;
            if(Math.Abs(value-binding.Baseline)>1e-9*Math.Max(1,Math.Abs(binding.Baseline)))
                throw new EngineException("NATIVE_WEAPON_BINDING","Weapon baseline differs from native fitting: "+binding.Key);
        }
    }
    public static void Overlay(DogmaGraph graph,ShipState ship,IReadOnlyList<NativeWeaponAttribute> bindings,IReadOnlyList<EffectState> effects,IReadOnlyDictionary<string,RangedEffectApplication?> ranges)
    {
        foreach(var effect in effects.Where(e=>EffectSystem.WeaponAttribute(e.Channel) is not null)){
            var intrinsic=effect.SourceId==ship.Id&&ship.Abilities.Any(a=>a.Id==effect.AbilityId&&a.Effects.Any(p=>p.LocalWeaponBoost));
            if(intrinsic){
                var turret=effect.Channel is EffectChannel.TurretTracking or EffectChannel.TurretOptimal or EffectChannel.TurretFalloff;
                var mapping=EveWeaponComputer.Mappings(turret?4559:6135).Single(m=>m.Channel==effect.Channel);
                var targets=EveWeaponComputer.Targets(graph,"ship",turret?4559:6135);
                var source="paid."+effect.Id;
                graph.Items.Add(new(){Id=source,OwnerId="character",ShipId="ship",Attributes=new(){[mapping.Source]=new(effect.Percent,"paid_weapon_computer")}});
                foreach(var target in targets)graph.Modifiers.Add(new(source+"."+target.Id,source,mapping.Source,target.Id,mapping.Target,6,true,turret?4559:6135));
                continue;
            }
            foreach(var binding in bindings.Where(b=>b.Channel==effect.Channel)){
                if(effect.RemoteTrackingBoost&&!graph.Items.Any(i=>i.Id==binding.ItemId&&i.Online&&i.CategoryId==7&&i.RequiredSkills.ContainsKey(3300)))continue;
                var id="external."+effect.Id+".weapon."+binding.AbilityId;
                DogmaRuntimeSource.AddPercent(graph,id,ranges[effect.Id]?.EffectivePercent??effect.Percent,"runtime_weapon_effect");
                // An explicitly named native default group joins fitted modifiers. Custom synthetic groups remain separate.
                graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,binding.ItemId,binding.AttributeId,6,effect.StackingGroup is not null,0,effect.StackingGroup??"default"));
            }
        }
    }
}
