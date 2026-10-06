using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Explicit linear member aggregation; all target math remains in EnergySystem.</summary>
public static class NativeFighterNeutralization
{
    public const string Policy="scripted-fitted-support-linear-neutralization-v9";
    public static bool Is(WorldState world,ShipState source,AbilityState ability)=>ability.Id=="neutralize"&&world.NativeFighters.TryGetValue(source.Id,out var b)&&b.Experiment.Policy==Policy;
    public static bool Capacitorless(NativeFighterBinding? binding,ShipState source,EnergyPayload payload)=>
        binding?.Experiment.Policy==Policy&&source.Fighter is not null&&source.Capacitor==0&&source.CapacitorRecharge is null
        &&payload.Operation=="neutralize"&&payload.Condition=="always";
    public static AbilityDefinition Build(NativeFighterBinding binding,Func<string,double,string,string> value){
        if(!binding.AbilityMetadata.Abilities.Any(a=>a.Slot==0&&a.AbilityId==11&&a.Duration?.EffectId==6434))
            throw new EngineException("FIGHTER_NEUTRALIZATION_SOURCE","Neutralizer policy requires the sourced neutralizer primary.");
        var effect=binding.Tackle.Records.Single(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6434).Row;
        var p=EveFighterSupport.Project(binding.Snapshot,binding.Roster,binding.AbilityMetadata,effect);
        if(p.Role!="neutralize"||p.ReceiverAttributeId!=2045||p.NeutralizationGj is null||p.FalloffMeters is null)
            throw new EngineException("FIGHTER_NEUTRALIZATION_SOURCE","Sourced neutralizer primary required.");
        return new(){Id="neutralize",Mechanism="energy",Ammo=0,AmmoPerActivation=0,FighterAbility=new(0),
            Stats=new(){["cycle"]=value("neutralize.cycle",p.CycleSeconds,"s"),["range"]=value("neutralize.optimal",p.OptimalMeters,"m"),["capacitorCost"]=value("neutralize.cost",0,"gj")},
            Energy=new("neutralize","always",value("neutralize.perMember",p.NeutralizationGj.Value,"gj"),value("neutralize.falloff",p.FalloffMeters.Value,"m"))};
    }
    public static EnergyPayload? Sample(WorldState world,ShipState source,AbilityState ability,int? members=null){
        if(!Is(world,source,ability))return null;
        var count=members??source.Fighter!.LivingMembers;
        if(count is <0 or >12||ability.Energy is null)throw new EngineException("FIGHTER_NEUTRALIZATION_SAMPLE","Bounded member snapshot and source payload required.");
        return ability.Energy with{Amount=AttributeEvaluator.Finite(ability.Energy.Amount*count)};
    }
}
