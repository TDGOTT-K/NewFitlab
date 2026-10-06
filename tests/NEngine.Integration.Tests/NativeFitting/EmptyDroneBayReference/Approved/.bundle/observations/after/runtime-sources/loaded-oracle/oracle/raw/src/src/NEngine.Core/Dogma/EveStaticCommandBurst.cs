using System.Text.Json;

namespace NEngine.Core.Dogma;

/// <summary>Local demand and bounded unresolved receiver footprint; never applies receiver buffs.</summary>
public static class EveStaticCommandBurst
{
    public const string TimingPolicy="command_burst_activation_cycles_excluding_reload_and_receivers_v1";
    public static bool Recognized(int effect)=>effect is >=6732 and <=6736;
    static readonly Lazy<JsonElement> Companion=new(()=>{
        using var stream=typeof(EveStaticCommandBurst).Assembly.GetManifestResourceStream("NEngine.CommandBurstDefinitions.json")
            ??throw new EngineException("COMMAND_BURST_COMPANION","Embedded complete companion definitions missing.");
        using var bytes=new MemoryStream();stream.CopyTo(bytes);var raw=bytes.ToArray();
        if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw)).ToLowerInvariant()!=NativeCommandBurst.CompanionSha256)
            throw new EngineException("COMMAND_BURST_COMPANION","Embedded source hash differs from the pinned companion revision.");
        using var document=JsonDocument.Parse(raw);return document.RootElement.Clone();
    });
    internal static JsonElement SourceDefinitions=>Companion.Value;
    internal static HashSet<string> ReceiverFootprint(DogmaGraph graph,DogmaItem source,JsonElement effect){
        Validate(graph,source,effect,true);
        if(source.OtherId is null)throw new EngineException("STATIC_COMMAND_BURST_SOURCE","Loaded source required for unresolved receivers.");
        var result=new HashSet<string>(StringComparer.Ordinal);var evaluator=new DogmaEvaluator(graph);var nonempty=0;
        foreach(var attribute in EveCommandBurst.IdAttributes){
            var value=evaluator.Evaluate(source.Id,attribute).Value;
            if(!double.IsFinite(value)||value<0||value>int.MaxValue||value!=Math.Truncate(value))
                throw new EngineException("COMMAND_BURST_SOURCE_SLOT","Integer buff identity required.");
            if(value==0)continue;
            nonempty++;
            var definition=EveCommandBurstSourceInputs.Definition(Companion.Value,(int)value);
            var descriptor=new CommandBurstPayload(definition.BuffId,definition.AggregateMode,definition.Selectors.Select(s=>new CommandBurstSelector(s.AttributeId,s.Domain=="item"?"ship":s.Domain,s.GroupId,s.RequiredSkillId)).ToArray()){Operation=definition.Operation};
            foreach(var selector in definition.Selectors){
                if(!graph.Definitions.ContainsKey(selector.AttributeId))throw new EngineException("COMMAND_BURST_NATIVE_ATTRIBUTE","Receiver attribute definition missing.");
                var native=new CommandBurstSelector(selector.AttributeId,selector.Domain=="item"?"ship":selector.Domain,selector.GroupId,selector.RequiredSkillId);
                foreach(var item in CommandBursts.Targets(graph,native,descriptor))result.Add(item.Id+"/"+selector.AttributeId);
            }
        }
        if(nonempty==0)throw new EngineException("COMMAND_BURST_SOURCE_SLOT","A loaded source requires a nonempty buff definition.");
        return result;
    }
    public static void Validate(DogmaGraph graph,DogmaItem node,JsonElement effect,bool isDefault){
        try{
            var id=effect.GetProperty("_key").GetInt32();
            if(!isDefault||node.CategoryId!=7||node.GroupId!=1770||node.Overheated||EveCommandBurst.SourceEffect(node.TypeId)!=id)
                throw new EngineException("STATIC_COMMAND_BURST_SOURCE","Reviewed cold default command burst source required.");
            EveCommandBurst.ValidateEffect(effect,id);
            if(effect.GetProperty("guid").GetString()!="")throw new EngineException("STATIC_COMMAND_BURST_SOURCE","Unexpected imperative command burst implementation.");
            foreach(var (attribute,unit) in new[]{(6,114),(73,101),(54,1)}){
                if(!node.Attributes.TryGetValue(attribute,out var value)||!double.IsFinite(value.Value)||value.Value<0
                    ||attribute!=6&&value.Value==0||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=unit)
                    throw new EngineException("STATIC_COMMAND_BURST_ATTRIBUTE","Explicit finite dimensioned source input required: "+attribute);
            }
        }catch(Exception e)when(e is KeyNotFoundException or InvalidOperationException or FormatException){
            throw new EngineException("STATIC_COMMAND_BURST_SOURCE","Incomplete or malformed command burst metadata.");
        }
    }
    public static CapacitorConsumer Consumer(string id,int effect,double cost,double cycleSeconds){
        if(!Recognized(effect)||!double.IsFinite(cost)||!double.IsFinite(cycleSeconds)||cost<0||cycleSeconds<=0)
            throw new EngineException("STATIC_COMMAND_BURST_TIMING","Nonnegative activation fee and positive cycle required.");
        // The same nominal activation-cycle demand used for other weapons. This is not
        // reload-amortized sustained demand, an ammunition guarantee, or a buff duration.
        return new(id,effect,cost,cycleSeconds,AttributeEvaluator.Finite(cost/cycleSeconds)){TimingPolicy=TimingPolicy};
    }
}
