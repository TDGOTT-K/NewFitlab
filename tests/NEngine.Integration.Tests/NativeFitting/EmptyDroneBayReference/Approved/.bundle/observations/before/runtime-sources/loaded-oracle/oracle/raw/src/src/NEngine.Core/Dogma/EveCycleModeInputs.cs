using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCycleModeInput(EveDataBinding Source,EveFitRequest Request,string ModuleId,int TypeId,int EffectId,
    long DurationUs,bool DisallowEarlyDeactivation,bool DisallowAutoRepeat,ScriptNumber CapacitorCostGJ,
    int? FuelTypeId,double FuelQuantity,JsonElement EffectMetadata,IReadOnlyDictionary<string,DogmaTrace> Inputs,
    EveFittingGraphSnapshot Inactive,EveFittingGraphSnapshot Active)
{
    public string RuleVersion=>EveCycleModeInputs.RuleVersion;
    public bool NativeBattleSupported=>false;
    public string Scope=>"fitted_source_pair_not_resource_transaction_or_runtime_admission";
}

public static class EveCycleModeInputs
{
    public const string RuleVersion="cycle-mode-native-inputs-v1";
    public static EveCycleModeInput Compile(SdeStore store,EveFitRequest request,string moduleId){
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1||selected[0] is not {Online:true,Active:false,Overheated:false,ChargeTypeId:null})
            throw new EngineException("CYCLE_MODE_SELECTION","Exactly one online inactive cold uncharged mode module required.");
        var item=selected[0];var type=store.Read("types",item.TypeId);var group=store.Read("groups",SdeCompiler.Integer(type,"groupID"));
        var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(store.Manifest.Source.BuildNumber!=3503375||!type.GetProperty("published").GetBoolean()||SdeCompiler.Integer(group,"categoryID")!=7||defaults.Length!=1)
            throw new EngineException("CYCLE_MODE_METADATA","Pinned published player module with one default effect required.");
        var effectId=SdeCompiler.Integer(defaults[0],"effectID");var effect=store.Read("dogmaEffects",effectId);
        if(effectId is not (4575 or 6581 or 6582 or 6658 or 8119 or 12597)||SdeCompiler.Integer(effect,"effectCategoryID")!=1
            ||!effect.TryGetProperty("guid",out var guid)||guid.GetString() is not ("effects.SiegeMode" or "effects.TriageMode")
            ||!effect.TryGetProperty("durationAttributeID",out var durationAttribute))
            throw new EngineException("CYCLE_MODE_METADATA","Reviewed sustained-mode family and duration metadata required.");
        var calculator=new EveFitting(store);
        EveCompiledFit State(EveFitRequest state){
            var analysis=calculator.Analyze(state);
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
                throw new EngineException("CYCLE_MODE_FIT","Source-covered resource-valid fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
            return calculator.Compile(state);
        }
        var cold=State(fit);var hot=State(fit with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{Active=true}:i).ToList()});
        var inactive=cold.ExportGraph();var active=hot.ExportGraph();var source="module."+moduleId;
        // Optional consumption attributes may not be requested by static metrics. Import
        // their source definitions into a private query graph, never invent a zero default.
        var queryGraph=DogmaGraphCopy.Copy(active.Graph);
        foreach(var id in new[]{713,714})if(!queryGraph.Definitions.ContainsKey(id)){
            var definition=store.Read("dogmaAttributes",id);
            queryGraph.Definitions[id]=new(id,definition.GetProperty("name").GetString()!,definition.TryGetProperty("unitID",out var unit)?unit.GetInt32():null,
                definition.TryGetProperty("defaultValue",out var value)?value.GetDouble():null,definition.GetProperty("stackable").GetBoolean());
        }
        var evaluator=new DogmaEvaluator(queryGraph);var inputs=new Dictionary<string,DogmaTrace>(StringComparer.Ordinal);
        DogmaTrace Read(int id,int? unit){var t=evaluator.Evaluate(source,id);if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("CYCLE_MODE_INPUT","Finite source input with expected unit required: "+id);inputs[t.Key]=t;return t;}
        var duration=Read(durationAttribute.GetInt32(),101).Value*1000;var early=Read(906,null).Value;
        var fuelType=Read(713,116).Value;var fuel=Read(714,138).Value;
        var cost=effect.TryGetProperty("dischargeAttributeID",out var discharge)?ScriptNumber.Known(Read(discharge.GetInt32(),114).Value):new(ScriptValueState.unknown,null,"DISCHARGE_METADATA_NOT_DECLARED");
        if(duration is <1 or >3_600_000_000L||duration!=Math.Truncate(duration)||early is not(0 or 1)||fuelType<0||fuelType>int.MaxValue||fuelType!=Math.Truncate(fuelType)||fuel<0||fuel>1e9||fuel>0&&fuelType==0||cost.Value<0)
            throw new EngineException("CYCLE_MODE_INPUT","Positive integral microsecond duration, boolean stop flag and valid resource inputs required; incomplete mutation templates are not executable.");
        foreach(var id in active.Graph.Items.Single(n=>n.Id==source).Attributes.Keys.Concat(SdeCompiler.Array(effect,"modifierInfo").Select(m=>SdeCompiler.Integer(m,"modifyingAttributeID"))).Distinct()){
            var trace=evaluator.Evaluate(source,id);inputs[trace.Key]=trace;
        }
        if(Wire.Hash(inactive.Graph.Items)!=Wire.Hash(active.Graph.Items)||Wire.Hash(inactive.Graph.Modifiers)!=Wire.Hash(active.Graph.Modifiers.Where(m=>m.SourceId!=source||m.EffectId!=effectId).ToList()))
            throw new EngineException("CYCLE_MODE_GRAPH_PAIR","Mode activation altered unrelated graph items or modifiers.");
        return new(cold.Source,fit,moduleId,item.TypeId,effectId,(long)duration,early==1,effect.GetProperty("disallowAutoRepeat").GetBoolean(),cost,
            fuelType==0?null:(int)fuelType,fuel,effect.Clone(),inputs,inactive,active);
    }
    public static void Verify(SdeStore store,EveCycleModeInput input){
        if(Wire.Hash(Compile(store,input.Request,input.ModuleId))!=Wire.Hash(input))throw new EngineException("CYCLE_MODE_BINDING","Mode input differs from retained source and request.");
    }
}
