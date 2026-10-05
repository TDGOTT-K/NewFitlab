using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeActivationCost(int EffectId,int? AttributeId);
public static class NativeActivationCostGraph
{
    public static string Key(string ability,NativeActivationCost binding)=>"module."+ability+"/"+binding.AttributeId;
    public static double Read(string ability,NativeActivationCost binding,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(binding is {EffectId:48,AttributeId:null})return 0;
        if(!traces.TryGetValue(Key(ability,binding),out var trace)||trace.UnitId!=114||!double.IsFinite(trace.Value)||trace.Value<0)
            throw new EngineException("NATIVE_ACTIVATION_COST","Missing or invalid activation discharge in GJ: "+ability);
        return trace.Value;
    }
    public static void Evaluate(NativeMotionBinding binding,DogmaEvaluator evaluator){
        foreach(var (id,cost) in binding.ActivationCosts)if(cost.AttributeId is int attribute)evaluator.Evaluate("module."+id,attribute);
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship){
        var modules=binding.Snapshot.Graph.Items.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        var expected=ship.Abilities.Where(a=>!CycleModeRuntime.IsMode(a)&&modules.Contains("module."+a.Id)).Select(a=>a.Id).Order(StringComparer.Ordinal);
        if(binding.ActivationCosts is null||!expected.SequenceEqual(binding.ActivationCosts.Keys.Order(StringComparer.Ordinal))
            ||binding.ActivationCosts.Values.Any(c=>c is null||c.EffectId<=0||(c.EffectId==48?c.AttributeId is not null:c.AttributeId is null or <=0)))
            throw new EngineException("NATIVE_ACTIVATION_COST","Discharge metadata must cover exactly the fitted runtime abilities.");
        var evaluator=new DogmaEvaluator(binding.Snapshot.Graph);Evaluate(binding,evaluator);var traces=evaluator.Traces();
        foreach(var (id,cost) in binding.ActivationCosts){
            if(cost.EffectId==48&&(binding.Snapshot.Graph.Items.Single(i=>i.Id=="module."+id).GroupId!=76||ship.Abilities.Single(a=>a.Id==id).Energy?.Operation!="inject"))
                throw new EngineException("NATIVE_ACTIVATION_COST","Discharge-free effect 48 belongs only to a native capacitor injector.");
            var actual=Read(id,cost,traces);var baseline=ship.Abilities.Single(a=>a.Id==id).CapacitorCost;
            if(Math.Abs(actual-baseline)>1e-9*Math.Max(1,baseline))throw new EngineException("NATIVE_ACTIVATION_COST","Flattened discharge differs from retained graph: "+id);
        }
    }
    public static void Overlay(DogmaGraph graph,NativeMotionBinding binding,IReadOnlyList<EffectState> effects){
        foreach(var effect in effects.Where(e=>e.Channel==EffectChannel.ActivationCost))
        foreach(var (ability,cost) in binding.ActivationCosts){
            if(cost.AttributeId is not int attribute)continue;
            var id="external."+effect.Id+".cost."+ability;
            DogmaRuntimeSource.AddPercent(graph,id,effect.Percent,"synthetic_activation_cost_percent");
            graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,"module."+ability,attribute,6,effect.StackingGroup is not null,0,effect.StackingGroup??"default"));
        }
    }
}
