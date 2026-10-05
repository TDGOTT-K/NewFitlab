using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeEnergyOutput(EnergyPayload Payload,long CycleUs,double OptimalMeters);
public static class NativeEnergyGraph
{
    public static IEnumerable<AbilityState> Abilities(NativeMotionBinding binding,ShipState ship){
        var modules=binding.Snapshot.Graph.Items.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        return ship.Abilities.Where(a=>a.Energy is not null&&modules.Contains("module."+a.Id));
    }
    public static IEnumerable<int> Attributes(AbilityState ability)=>ability.Energy!.Operation switch{
        "neutralize"=>new[]{97,73,54,2044},"nosferatu"=>new[]{90,73,54,2044,1945},"transmit"=>new[]{90,73,54,2044},"inject"=>new[]{73,1795,38,56},
        _=>throw new EngineException("NATIVE_ENERGY_UNSUPPORTED","Unbound native energy operation.")};
    public static NativeEnergyOutput Read(NativeMotionBinding binding,AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(NativeCapacitorInjector.Is(ability)){
            var p=NativeCapacitorInjector.Read(binding,ability,traces);
            if(p.CycleSeconds is <.001 or >3600)throw new EngineException("NATIVE_ENERGY_VALUE","Energy cycle must be 1ms..1h.");
            return new(new("inject","always",p.AmountGj),checked((long)Math.Round(p.CycleSeconds*1e6)),0);
        }
        double Read(int id,int unit){var key="module."+ability.Id+"/"+id;
            if(!traces.TryGetValue(key,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)
                throw new EngineException("NATIVE_ENERGY_VALUE","Invalid native energy input: "+key);
            return t.Value;
        }
        _=Attributes(ability);var nos=ability.Energy!.Operation=="nosferatu";var transfer=ability.Energy.Operation!="neutralize";var amount=Read(transfer?90:97,transfer?120:114);
        var duration=Read(73,101);if(duration is <1 or >3600000)throw new EngineException("NATIVE_ENERGY_VALUE","Energy cycle must be 1ms..1h.");
        var cycle=checked((long)Math.Round(duration*1000));var optimal=Read(54,1);var falloff=Read(2044,1);_=EnergyRange.Maximum(optimal,falloff);
        var nosOverride=nos?Read(1945,137):0;if(nosOverride is not (0 or 1))throw new EngineException("NATIVE_ENERGY_VALUE","Boolean NOS override required.");
        var payload=new EnergyPayload(ability.Energy.Operation,nos&&nosOverride==0?"source_amount_lower":"always",amount,falloff);EnergySystem.ValidatePayload(payload);
        return new(payload,cycle,optimal);
    }
    public static void Evaluate(NativeMotionBinding binding,ShipState ship,DogmaEvaluator evaluator){
        foreach(var ability in Abilities(binding,ship)){
            foreach(var id in Attributes(ability))evaluator.Evaluate("module."+ability.Id,id);
            if(NativeCapacitorInjector.Is(ability)){evaluator.Evaluate("charge."+ability.Id,67);evaluator.Evaluate("charge."+ability.Id,161);}
        }
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        foreach(var ability in Abilities(binding,ship)){
            var output=Read(binding,ability,traces);
            if(NativeCapacitorInjector.Is(ability))NativeCapacitorInjector.Validate(binding,ability,traces);
            if(output.Payload!=ability.Energy||output.CycleUs!=ability.CycleUs||output.OptimalMeters!=ability.Range)
                throw new EngineException("NATIVE_ENERGY_BINDING","Energy baseline differs from retained module: "+ability.Id);
        }
    }
}
