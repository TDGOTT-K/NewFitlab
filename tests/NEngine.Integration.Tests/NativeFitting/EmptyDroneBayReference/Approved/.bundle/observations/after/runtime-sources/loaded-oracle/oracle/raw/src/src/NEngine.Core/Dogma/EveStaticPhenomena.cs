using NEngine.Core.Data;
namespace NEngine.Core.Dogma;

public sealed record EvePhenomenaReceipt(string SourceId,EveDataBinding Data,string FitHash,string ModuleId,int TypeId,
    IReadOnlyDictionary<string,DogmaTrace> Inputs,IReadOnlyList<CommandBurstSourceSlot> Slots);
public sealed record EveStaticPhenomenaProjection(IReadOnlyList<EvePhenomenaReceipt> Sources,IReadOnlyList<EveStaticCommandBurstBinding> Bindings)
{
    public string RuleVersion=>EveStaticPhenomena.RuleVersion;
    public string Scope=>"assumed_reception_not_range_eligibility_activation_payment_or_runtime";
    public int CompanionRevision=>3542233;
    public string CompanionSha256=>NativeCommandBurst.CompanionSha256;
    public bool GrantsRuntimeAdmission=>false;
}
public static class EveStaticPhenomena
{
    public const string RuleVersion="static-phenomena-assumed-reception-v1";
    public static EveStaticPhenomenaProjection Apply(SdeStore store,DogmaGraph graph,IReadOnlyList<EveStaticCommandBurstSource> sources){
        EveStaticCommandBurstContext.Validate(sources);
        var receipts=new List<EvePhenomenaReceipt>();var effects=new List<EffectState>();var origins=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var source in sources.OrderBy(s=>s.SourceId,StringComparer.Ordinal)){
            var fit=Wire.Clone(source.Fit);
            if(fit.Items is null||fit.Items.Any(i=>i is null))throw new EngineException("PHENOMENA_SOURCE_STATE","A complete source item list is required.");
            var selected=fit.Items.Where(i=>i.Id==source.ModuleId).ToArray();
            if(selected.Length!=1||selected[0] is not{Online:true,Active:false,Overheated:false,Mutation:null,ChargeTypeId:null})
                throw new EngineException("PHENOMENA_SOURCE_STATE","One online inactive cold unmutated uncharged source is required.");
            var item=selected[0];var td=store.Read("typeDogma",item.TypeId);var refs=SdeCompiler.Array(td,"dogmaEffects").ToArray();var raw=store.Read("types",item.TypeId);
            if(raw.GetProperty("groupID").GetInt32()!=1815||refs.Count(r=>r.GetProperty("isDefault").GetBoolean())!=1||!refs.Any(r=>r.GetProperty("effectID").GetInt32()==6753&&r.GetProperty("isDefault").GetBoolean()))
                throw new EngineException("PHENOMENA_SOURCE","Native phenomena module and default6753 required.");
            var e=store.Read("dogmaEffects",6753);
            bool Number(string key,int expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==System.Text.Json.JsonValueKind.Number&&v.GetInt32()==expected;
            if(e.GetProperty("name").GetString()!="moduleTitanEffectGenerator"||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)||!Number("rangeAttributeID",54)
                ||e.TryGetProperty("modifierInfo",out _)||e.GetProperty("guid").GetString()!=""||e.GetProperty("isWarpSafe").ValueKind!=System.Text.Json.JsonValueKind.True
                ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","isOffensive","disallowAutoRepeat"}.Any(k=>!e.TryGetProperty(k,out var flag)||flag.ValueKind!=System.Text.Json.JsonValueKind.False)
                ||new[]{"falloffAttributeID","resistanceAttributeID","fittingUsageChanceAttributeID","distribution"}.Any(k=>e.TryGetProperty(k,out _)))
                throw new EngineException("PHENOMENA_SIGNATURE","Unreviewed phenomena activation signature.");
            var compiled=new EveFitting(store).Compile(fit);var sg=compiled.ExportGraph().Graph;var node=sg.Items.Single(n=>n.Id=="module."+item.Id);
            if(!node.RequiredSkills.ContainsKey(43728))throw new EngineException("PHENOMENA_SOURCE","Phenomena generation skill binding required.");
            var evaluator=new DogmaEvaluator(sg);var slots=new List<CommandBurstSourceSlot>();
            double Read(int attr,int? unit){
                if(!node.Attributes.TryGetValue(attr,out var rawValue)||rawValue.Origin=="declared_dogma_default")throw new EngineException("PHENOMENA_ATTRIBUTE","Explicit module parameter required: "+attr);
                var value=evaluator.Evaluate(node.Id,attr);if(value.UnitId!=unit||!double.IsFinite(value.Value))throw new EngineException("PHENOMENA_ATTRIBUTE","Finite unit-correct parameter required: "+attr);return value.Value;
            }
            for(int i=0;i<4;i++){
                int idAttr=EveCommandBurst.IdAttributes[i],valueAttr=EveCommandBurst.ValueAttributes[i];var id=Read(idAttr,null);var value=Read(valueAttr,null);
                if(id<39||id>54||id!=Math.Truncate(id)||value is <-100 or >1000)throw new EngineException("PHENOMENA_SLOT","Reviewed phenomena buff39..54 and bounded percentage required.");
                var definition=EveCommandBurstSourceInputs.Definition(EveStaticCommandBurst.SourceDefinitions,(int)id);
                if(definition.Operation!="PostPercent")throw new EngineException("PHENOMENA_SLOT","Only reviewed percentage sources admitted.");
                slots.Add(new(i+1,idAttr,valueAttr,(int)id,value,definition));
                var identity="static-phenomena-"+Wire.Hash(new{source.SourceId,BuffId=(int)id});origins[identity]=source.SourceId;
                effects.Add(new(){Id=identity,CauseId=identity,SourceId=source.SourceId,AbilityId=source.ModuleId,TargetId="ship",RuleId=identity,Channel=EffectChannel.CommandBurst,Percent=value,
                    CommandBurst=new((int)id,definition.AggregateMode,definition.Selectors.Select(s=>new CommandBurstSelector(s.AttributeId,s.Domain=="item"?"ship":s.Domain,s.GroupId,s.RequiredSkillId)).ToArray()){Operation=definition.Operation,Policy=RuleVersion}});
            }
            if(slots.Select(s=>s.BuffId).Distinct().Count()!=4)throw new EngineException("PHENOMENA_SLOT","Four distinct phenomena buffs required.");
            foreach(var (attr,unit) in new[]{(6,114),(73,101),(54,1),(2535,101)})if(Read(attr,unit)<0)throw new EngineException("PHENOMENA_ATTRIBUTE","Negative source parameter.");
            receipts.Add(new(source.SourceId,compiled.Source,compiled.FitHash,source.ModuleId,item.TypeId,evaluator.Traces(),slots));
        }
        var bindings=CommandBursts.Winners(effects).Select(e=>{
            var keys=e.CommandBurst!.Selectors.SelectMany(s=>CommandBursts.Targets(graph,s,e.CommandBurst).Select(t=>t.Id+"/"+s.AttributeId)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            return new EveStaticCommandBurstBinding(e.CommandBurst.BuffId,origins[e.Id],e.CommandBurst.Operation,e.Percent,keys.Length==0?"resolved_no_targets":"bound_to_graph",keys);
        }).OrderBy(b=>b.BuffId).ToArray();
        CommandBursts.Overlay(graph,effects);return new(receipts,bindings);
    }
}
