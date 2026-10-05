using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>Preparation only. Static paired graphs are not runtime admission or a payment policy.</summary>
public sealed record EveBastionInput(EveDataBinding Source,EveFitRequest Request,string ModuleId,int TypeId,
    long DurationUs,bool DisallowEarlyDeactivation,bool DisallowAutoRepeat,ScriptNumber CapacitorCostGJ,
    JsonElement EffectMetadata,IReadOnlyDictionary<string,DogmaTrace> ModuleInputs,
    EveFittingGraphSnapshot Inactive,EveFittingGraphSnapshot Active)
{
    public string RuleVersion=>EveBastionInputs.RuleVersion;
    public bool NativeBattleSupported=>false;
    public string Scope=>"source_bound_static_pair_not_runtime_admission_or_payment_policy";
}

public static class EveBastionInputs
{
    public const string RuleVersion="bastion-native-inputs-v1";
    public const int EffectId=6658;
    public static EveBastionInput Compile(SdeStore store,EveFitRequest request,string moduleId){
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1||selected[0] is not {Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null})
            throw new EngineException("BASTION_SELECTION","Select exactly one online inactive cold uncharged unmutated module.");
        var item=selected[0];var type=store.Read("types",item.TypeId);var effect=store.Read("dogmaEffects",EffectId);
        var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(store.Manifest.Source.BuildNumber!=3503375||SdeCompiler.Integer(type,"groupID")!=515||!type.GetProperty("published").GetBoolean()
            ||defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=EffectId
            ||effect.GetProperty("name").GetString()!="moduleBonusBastionModule"||SdeCompiler.Integer(effect,"effectCategoryID")!=1
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=73||effect.GetProperty("isWarpSafe").GetBoolean()
            ||!effect.GetProperty("isOffensive").GetBoolean()||effect.GetProperty("isAssistance").GetBoolean())
            throw new EngineException("BASTION_METADATA","Pinned published Bastion effect and activation metadata required.");
        // Missing discharge metadata is not permission to assume zero payment. This preparation
        // compiler deliberately cannot authorize activation, even when all static modifiers compile.
        if(effect.TryGetProperty("dischargeAttributeID",out _))
            throw new EngineException("BASTION_METADATA","Discharge source changed; review the previously unavailable payment policy.");
        var calculator=new EveFitting(store);
        EveCompiledFit State(EveFitRequest state){
            var analysis=calculator.Analyze(state);
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
                throw new EngineException("BASTION_FIT","Source-covered resource-valid fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
            return calculator.Compile(state);
        }
        var cold=State(fit);var activeFit=fit with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{Active=true}:i).ToList()};
        var hot=State(activeFit);
        var inactive=cold.ExportGraph();var active=hot.ExportGraph();
        var sourceId="module."+moduleId;var node=active.Graph.Items.Single(n=>n.Id==sourceId);var evaluator=new DogmaEvaluator(active.Graph);
        var inputs=new Dictionary<string,DogmaTrace>(StringComparer.Ordinal);
        foreach(var attribute in node.Attributes.Keys.Concat(SdeCompiler.Array(effect,"modifierInfo").Select(m=>SdeCompiler.Integer(m,"modifyingAttributeID"))).Distinct().Order()){
            var trace=evaluator.Evaluate(sourceId,attribute);inputs.Add(trace.Key,trace);
        }
        DogmaTrace Explicit(int attribute,int? unit){
            if(!node.Attributes.ContainsKey(attribute)||!inputs.TryGetValue(sourceId+"/"+attribute,out var trace)||trace.UnitId!=unit||!double.IsFinite(trace.Value))
                throw new EngineException("BASTION_INPUT","Explicit finite sourced input with expected unit required: "+attribute);
            return trace;
        }
        var duration=Explicit(73,101).Value*1000;var early=Explicit(906,null).Value;
        if(duration is <1 or >3_600_000_000L||duration!=Math.Truncate(duration)||early is not (0 or 1))
            throw new EngineException("BASTION_INPUT","Integral positive microsecond cycle and boolean early-deactivation flag required.");
        if(Wire.Hash(inactive.Graph.Items)!=Wire.Hash(active.Graph.Items)
            ||Wire.Hash(inactive.Graph.Modifiers)!=Wire.Hash(active.Graph.Modifiers.Where(m=>m.SourceId!=sourceId||m.EffectId!=EffectId).ToList()))
            throw new EngineException("BASTION_GRAPH_PAIR","Activation changed stored fitting items or unrelated modifiers.");
        return new(cold.Source,fit,moduleId,item.TypeId,(long)duration,early==1,effect.GetProperty("disallowAutoRepeat").GetBoolean(),
            new(ScriptValueState.unknown,null,"DISCHARGE_METADATA_NOT_DECLARED"),effect.Clone(),inputs,inactive,active);
    }
    public static void Verify(SdeStore store,EveBastionInput input){
        if(Wire.Hash(Compile(store,input.Request,input.ModuleId))!=Wire.Hash(input))
            throw new EngineException("BASTION_BINDING","Bastion input or paired graphs differ from the retained native request and source.");
    }
}
