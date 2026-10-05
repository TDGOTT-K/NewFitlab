using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record CommandBurstSourceSelector(string Domain,int AttributeId,int? GroupId,int? RequiredSkillId);
public sealed record CommandBurstSourceDefinition(int BuffId,string Operation,string AggregateMode,IReadOnlyList<CommandBurstSourceSelector> Selectors,JsonElement Metadata);
public sealed record CommandBurstSourceSlot(int Slot,int IdAttributeId,int ValueAttributeId,int BuffId,double Value,CommandBurstSourceDefinition? Definition);
public sealed record EveCommandBurstSourceInput(EveDataBinding Source,EveFitRequest Request,string ModuleId,int ModuleTypeId,int ChargeTypeId,int EffectId,
    IReadOnlyDictionary<string,DogmaTrace> Inputs,IReadOnlyList<CommandBurstSourceSlot> Slots)
{
    public string RuleVersion=>EveCommandBurstSourceInputs.RuleVersion;
    public int CompanionRevision=>3542233;
    public string CompanionSha256=>NativeCommandBurst.CompanionSha256;
    public string Scope=>"complete_fitted_source_slots_not_receiver_admission_or_runtime_support";
    public string RecipientDomainState=>"unknown_requires_separate_receiver_rule_validation";
    public bool GrantsRuntimeAdmission=>false;
}

/// <summary>Lossless source definitions. Source location selectors are NOT rewritten as module-only selectors.</summary>
public static class EveCommandBurstSourceInputs
{
    public const string RuleVersion="command-burst-complete-source-input-v1";
    public static EveCommandBurstSourceInput Compile(SdeStore store,EveFitRequest request,string moduleId,string companionPath){
        if(SdeCompiler.FileHash(companionPath)!=NativeCommandBurst.CompanionSha256)
            throw new EngineException("COMMAND_BURST_COMPANION","The complete pinned DBuff 3542233 file is required; do not mix selectors from another revision.");
        using var companion=JsonDocument.Parse(File.ReadAllBytes(companionPath));
        return Compile(store,request,moduleId,companion.RootElement);
    }
    internal static EveCommandBurstSourceInput Compile(SdeStore store,EveFitRequest request,string moduleId,JsonElement companion){
        if(request?.Items is null||request.Items.Any(i=>i is null)||string.IsNullOrWhiteSpace(moduleId))throw new EngineException("COMMAND_BURST_SELECTION","Complete fit and module identity required.");
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(selected.Length!=1||selected[0] is not {Online:true,Active:false,Overheated:false,Mutation:null,ChargeTypeId:not null})
            throw new EngineException("COMMAND_BURST_SELECTION","One online inactive cold unmutated loaded source is required.");
        var calculator=new EveFitting(store);var analysis=calculator.Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0)throw new EngineException("COMMAND_BURST_SOURCE_COVERAGE","Complete cold fitting coverage is required; ignored or unsupported effects cannot produce authoritative source parameters.");
        var item=selected[0];var compiled=calculator.Compile(fit);var graph=compiled.ExportGraph().Graph;
        EveCommandBurst.ValidateSourcePair(store,graph.Items.Single(i=>i.Id=="module."+moduleId),graph.Items.Single(i=>i.Id=="charge."+moduleId));
        var evaluator=new DogmaEvaluator(graph);NativeCommandBurst.Evaluate(moduleId,evaluator);var traces=evaluator.Traces();
        double Read(int attribute){
            var trace=traces["module."+moduleId+"/"+attribute];
            if(trace.UnitId is not null||!double.IsFinite(trace.Value))throw new EngineException("COMMAND_BURST_SOURCE_SLOT","Finite unit-correct native slot required.");
            return trace.Value;
        }
        var slots=new List<CommandBurstSourceSlot>();
        for(var i=0;i<4;i++){
            var id=Read(EveCommandBurst.IdAttributes[i]);var value=Read(EveCommandBurst.ValueAttributes[i]);
            if(id<0||id>int.MaxValue||id!=Math.Truncate(id)||id==0&&value!=0)
                throw new EngineException("COMMAND_BURST_SOURCE_SLOT","Buff identity must be a nonnegative integer; empty slots require explicit zero strength.");
            slots.Add(new(i+1,EveCommandBurst.IdAttributes[i],EveCommandBurst.ValueAttributes[i],(int)id,value,id==0?null:Definition(companion,(int)id)));
        }
        if(slots.All(s=>s.BuffId==0)||slots.Where(s=>s.BuffId!=0).Select(s=>s.BuffId).Distinct().Count()!=slots.Count(s=>s.BuffId!=0))
            throw new EngineException("COMMAND_BURST_SOURCE_SLOT","At least one distinct buff is required; duplicate identities are not silently aggregated.");
        return new(compiled.Source,fit,moduleId,item.TypeId,item.ChargeTypeId!.Value,EveCommandBurst.SourceEffect(item.TypeId),traces,slots);
    }
    internal static CommandBurstSourceDefinition Definition(JsonElement companion,int id){
        if(!companion.TryGetProperty(id.ToString(System.Globalization.CultureInfo.InvariantCulture),out var row))
            throw new EngineException("COMMAND_BURST_COMPANION_ENTRY","Fitted buff identity is absent from the pinned companion.");
        var operation=row.GetProperty("operationName").GetString()!;
        CommandBursts.OperationCode(operation);
        var aggregate=row.GetProperty("aggregateMode").GetString();
        if(aggregate is not ("Minimum" or "Maximum"))throw new EngineException("COMMAND_BURST_COMPANION_OPERATION","Unreviewed source aggregation operation.");
        var selectors=new List<CommandBurstSourceSelector>();
        foreach(var (field,domain,group,skill) in new[]{("itemModifiers","item",false,false),("locationModifiers","location",false,false),
            ("locationGroupModifiers","location_group",true,false),("locationRequiredSkillModifiers","location_required_skill",false,true)}){
            foreach(var s in row.GetProperty(field).EnumerateArray()){
                var attr=s.GetProperty("dogmaAttributeID").GetInt32();int? gid=group?s.GetProperty("groupID").GetInt32():null;int? sid=skill?s.GetProperty("skillID").GetInt32():null;
                if(attr<=0||gid is <=0||sid is <=0||s.EnumerateObject().Count()!=(group||skill?2:1))
                    throw new EngineException("COMMAND_BURST_COMPANION_SELECTOR","Complete reviewed source selector shape required.");
                selectors.Add(new(domain,attr,gid,sid));
            }
        }
        if(selectors.Count==0||selectors.Distinct().Count()!=selectors.Count)throw new EngineException("COMMAND_BURST_COMPANION_SELECTOR","Nonempty distinct source selectors required.");
        return new(id,operation,aggregate!,selectors,row.Clone());
    }
    public static void Verify(SdeStore store,EveCommandBurstSourceInput input,string companionPath){
        if(input is null)throw new EngineException("COMMAND_BURST_SOURCE_VERIFY","Complete source input required.");
        var expected=Compile(store,input.Request,input.ModuleId,companionPath);
        if(Wire.Hash(input)!=Wire.Hash(expected))throw new EngineException("COMMAND_BURST_SOURCE_VERIFY","Source binding, fitted traces, all four slots and companion definitions must reproduce exactly.");
    }
}
