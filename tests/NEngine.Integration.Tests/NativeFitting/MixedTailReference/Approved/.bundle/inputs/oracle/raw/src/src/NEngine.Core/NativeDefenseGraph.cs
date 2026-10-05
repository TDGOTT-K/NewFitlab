using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeDefenseAttribute(EffectChannel Channel,string Layer,string AttributeName,int AttributeId,double Baseline)
{
    public string Key=>"ship/"+AttributeId;
}
public static class NativeDefenseGraph
{
    public static IReadOnlyList<NativeDefenseAttribute> Bindings(ShipState ship)
    {
        if(ship.Defense is null)return [];
        var result=new List<NativeDefenseAttribute>();
        foreach(var row in ShipMetrics.DefenseAttributes){
            var values=ship.Defense.Layers.Single(l=>l.Name==row.Name).Resonances;
            foreach(var (component,id,value) in new[]{("Em",row.Em,values.Em),("Explosive",row.Explosive,values.Explosive),("Kinetic",row.Kinetic,values.Kinetic),("Thermal",row.Thermal,values.Thermal)}){
                var name=row.Name+component;
                result.Add(new(Enum.Parse<EffectChannel>(name,true),row.Name,name,id,value));
            }
        }
        return result;
    }
    public static void Validate(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        foreach(var binding in Bindings(ship))
            if(!traces.TryGetValue(binding.Key,out var trace)||trace.UnitId!=108||trace.Value!=binding.Baseline)
                throw new EngineException("NATIVE_DEFENSE_BINDING","Defense baseline differs from native fitting: "+binding.Key);
    }
    public static void Overlay(DogmaGraph graph,IReadOnlyList<NativeDefenseAttribute> bindings,IReadOnlyList<EffectState> effects)
    {
        foreach(var effect in effects.Where(e=>EffectSystem.DefenseAttribute(e.Channel) is not null)){
            var binding=bindings.SingleOrDefault(b=>b.Channel==effect.Channel)??throw new EngineException("NATIVE_DEFENSE_BINDING","Native defense target missing.");
            var id="external."+effect.Id+".defense";
            DogmaRuntimeSource.AddPercent(graph,id,effect.Percent,"runtime_resonance_percent");
            graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,"ship",binding.AttributeId,6,effect.StackingGroup is not null,0,effect.StackingGroup??"default"));
        }
    }
}
