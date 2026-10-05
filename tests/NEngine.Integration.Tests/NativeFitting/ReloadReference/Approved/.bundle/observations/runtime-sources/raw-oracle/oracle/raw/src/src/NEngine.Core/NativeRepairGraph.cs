using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeRepairAttribute(string AbilityId,string Layer,string ItemId,int AttributeId,double Baseline)
{
    public string Key=>ItemId+"/"+AttributeId;
}
public static class NativeRepairGraph
{
    public static long Cycle(AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces){var key="module."+ability.Id+"/73";if(!traces.TryGetValue(key,out var t)||t.UnitId!=101||!double.IsFinite(t.Value)||t.Value is <1 or >3600000)throw new EngineException("NATIVE_REPAIR_CYCLE","Explicit bounded native repair duration required.");return checked((long)Math.Round(t.Value*1000));}
    public static IReadOnlyList<NativeRepairAttribute> Bindings(ShipState ship)=>ship.Abilities.Where(a=>a.Repair is not null).Select(a=>
        new NativeRepairAttribute(a.Id,a.Repair!.Layer,"module."+a.Id,a.Repair.Layer switch{
            "shield"=>68,"armor"=>84,"hull"=>83,_=>throw new EngineException("NATIVE_REPAIR_UNSUPPORTED","Unsupported native repair layer.")},a.Repair.Amount)).ToArray();
    public static void Validate(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        foreach(var a in ship.Abilities.Where(a=>a.Repair is not null))if(Cycle(a,traces)!=a.CycleUs)throw new EngineException("NATIVE_REPAIR_CYCLE","Repair duration differs from native graph.");
        foreach(var binding in Bindings(ship))
            if(!traces.TryGetValue(binding.Key,out var trace)||trace.UnitId!=113||trace.Value!=binding.Baseline)
                throw new EngineException("NATIVE_REPAIR_BINDING","Repair amount differs from native module: "+binding.Key);
        if(!traces.TryGetValue("ship/2116",out var receiver)||receiver.UnitId!=108||receiver.Value!=ship.RemoteAssistance.Multiplier
            ||!traces.TryGetValue("ship/854",out var allowed)||allowed.UnitId!=137||allowed.Value!=(ship.RemoteAssistance.Allowed?0:1))
            throw new EngineException("NATIVE_REPAIR_BINDING","Remote assistance differs from native fitting.");
    }
    public static void Overlay(DogmaGraph graph,IReadOnlyList<NativeRepairAttribute> bindings,IReadOnlyList<EffectState> effects)
    {
        foreach(var effect in effects){
            void Add(string suffix,string target,int attribute){
                var id="external."+effect.Id+".repair."+suffix;
                DogmaRuntimeSource.AddPercent(graph,id,effect.Percent,"runtime_repair_percent");
                graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,target,attribute,6,effect.StackingGroup is not null,0,effect.StackingGroup??"default"));
            }
            if(effect.Channel==EffectChannel.RemoteRepairReceived)Add("receiver","ship",2116);
            else if(RepairSystem.ChannelLayer(effect.Channel) is string layer)
                foreach(var binding in bindings.Where(b=>b.Layer==layer))Add(binding.AbilityId,binding.ItemId,binding.AttributeId);
        }
    }
}
