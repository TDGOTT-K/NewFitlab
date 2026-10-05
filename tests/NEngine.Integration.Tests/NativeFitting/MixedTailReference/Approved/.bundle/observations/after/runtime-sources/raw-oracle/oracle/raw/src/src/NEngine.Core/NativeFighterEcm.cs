using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Explicit linear living-member strength, one squadron draw, and experimental zero payment.</summary>
public static class NativeFighterEcm
{
    public const string Policy="scripted-fitted-support-linear-ecm-zero-cost-single-roll-experiment-v11";
    public const string SourceCostState="unknown";
    public const string SourceCostReason="EFFECT_HAS_NO_DISCHARGE_BINDING";
    public static double? SourceCostGJ=>null;
    public const double ExperimentalCostGJ=0;
    public static bool Is(WorldState world,ShipState source,AbilityState ability)=>ability.Id=="ecm"
        &&world.NativeFighters.TryGetValue(source.Id,out var binding)&&binding.Experiment.Policy==Policy;
    public static AbilityDefinition Build(NativeFighterBinding binding,Func<string,double,string,string> value){
        if(!binding.AbilityMetadata.Abilities.Any(a=>a.Slot==0&&a.AbilityId==12&&a.Duration?.EffectId==6437))
            throw new EngineException("FIGHTER_ECM_SOURCE","ECM policy requires the sourced ECM primary.");
        var effect=binding.Tackle.Records.Single(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6437).Row;
        if(effect.TryGetProperty("dischargeAttributeID",out _))
            throw new EngineException("FIGHTER_ECM_SOURCE","Unknown-cost zero-payment experiment cannot override a sourced discharge binding.");
        var input=EveFighterSupport.Project(binding.Snapshot,binding.Roster,binding.AbilityMetadata,effect);
        if(input.Role!="ecm"||input.EcmStrengths is null||input.FalloffMeters is null||input.ReceiverAttributeId!=2253
            ||SensorStrength.Bindings.Any(b=>SensorStrength.Value(input.EcmStrengths,b.Channel)*input.MaximumMembers>1e9))
            throw new EngineException("FIGHTER_ECM_SOURCE","Bounded sourced per-member ECM strengths and receiver required.");
        var strengths=input.EcmStrengths;var duration=value("ecm.duration",input.CycleSeconds,"s");
        return new(){Id="ecm",Mechanism="effect",Ammo=0,AmmoPerActivation=0,FighterAbility=new(0),
            Stats=new(){["cycle"]=duration,["range"]=value("ecm.optimal",input.OptimalMeters,"m"),
                ["capacitorCost"]=value("ecm.experimentalCost",ExperimentalCostGJ,"gj")},
            Effects=[new(){Id="ecm",Channel=EffectChannel.Ecm,DurationRef=duration,ChanceRef=value("ecm.chance",1,"scalar"),
                Ecm=new(value("ecm.radarPerMember",strengths.Radar,"scalar"),value("ecm.ladarPerMember",strengths.Ladar,"scalar"),
                    value("ecm.magnetometricPerMember",strengths.Magnetometric,"scalar"),value("ecm.gravimetricPerMember",strengths.Gravimetric,"scalar"),
                    value("ecm.falloff",input.FalloffMeters.Value,"m"))}]};
    }
    public static void ValidateDefinition(WorldState world,ShipState source,AbilityState ability){
        if(!world.NativeFighters.TryGetValue(source.Id,out var binding)||binding.Experiment.Policy!=Policy)return;
        if(!Is(world,source,ability)||source.Fighter is null||source.Capacitor!=0||source.CapacitorRecharge is not null
            ||ability.Mechanism!="effect"||ability.CapacitorCost!=ExperimentalCostGJ||ability.Effects.Count!=1
            ||ability.Effects[0].Ecm is null||ability.Effects[0].Channel!=EffectChannel.Ecm||ability.Effects[0].DurationUs!=ability.CycleUs)
            throw new EngineException("FIGHTER_ECM_DEFINITION","Exactly one capacitorless source-bound ECM primary required.");
        EcmSystem.ValidatePayload(ability.Effects[0]);
    }
    public static IReadOnlyList<EffectPayload>? Sample(WorldState world,ShipState source,AbilityState ability,int? members=null){
        if(!Is(world,source,ability))return null;
        var count=members??source.Fighter!.LivingMembers;
        if(count is <0 or >12||ability.Effects.Count!=1||ability.Effects[0].Ecm is not {} settings)
            throw new EngineException("FIGHTER_ECM_SAMPLE","Bounded living-member sample and ECM source payload required.");
        var strengths=settings.Strengths;
        var sampled=new SensorStrengths(AttributeEvaluator.Finite(strengths.Radar*count),AttributeEvaluator.Finite(strengths.Ladar*count),
            AttributeEvaluator.Finite(strengths.Magnetometric*count),AttributeEvaluator.Finite(strengths.Gravimetric*count));
        SensorStrength.Validate(sampled);
        return [ability.Effects[0] with{Ecm=settings with{Strengths=sampled}}];
    }
    public static IReadOnlyList<EffectPayload>? SampleAt(WorldState world,ShipState source,AbilityState ability,long sequence){
        if(!Is(world,source,ability))return null;
        var activation=world.FighterActivations.SingleOrDefault(a=>a.Sequence==sequence&&a.SquadronId==source.Id&&a.AbilityId==ability.Id);
        if(activation?.Members is null||activation.Members.Count==0)
            throw new EngineException("CHECKPOINT_FIGHTER_ECM","A paid ECM attempt requires its original living-member sample.");
        return Sample(world,source,ability,activation.Members.Count);
    }
    public static void ValidateHistory(WorldState world){
        foreach(var (id,binding) in world.NativeFighters.Where(p=>p.Value.Experiment.Policy==Policy)){
            var source=world.Ships.Single(s=>s.Id==id);var ability=source.Abilities.Single(a=>a.Id=="ecm");
            var activations=world.FighterActivations.Where(a=>a.SquadronId==id&&a.AbilityId==ability.Id).ToArray();
            var attempts=world.EcmAttempts.Where(a=>a.SourceId==id&&a.AbilityId==ability.Id).ToArray();
            if(activations.Length!=attempts.Length)
                throw new EngineException("CHECKPOINT_FIGHTER_ECM","Each paid ECM cycle requires exactly one squadron attempt.");
            foreach(var activation in activations){
                var attempt=attempts.SingleOrDefault(a=>a.ActivationSequence==activation.Sequence);
                var payload=SampleAt(world,source,ability,activation.Sequence)!.Single();
                if(attempt?.Roll.Ecm is not {} sample||sample.TimeUs!=activation.TimeUs||sample.Settings!=payload.Ecm)
                    throw new EngineException("CHECKPOINT_FIGHTER_ECM","ECM settings differ from the original source and member sample.");
            }
        }
    }
}
