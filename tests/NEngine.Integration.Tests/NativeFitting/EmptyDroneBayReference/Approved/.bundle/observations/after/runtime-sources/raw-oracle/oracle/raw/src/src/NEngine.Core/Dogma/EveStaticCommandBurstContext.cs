using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveStaticCommandBurstSource(string SourceId,EveFitRequest Fit,string ModuleId);
public sealed record EveStaticCommandBurstReceipt(string SourceId,EveCommandBurstSourceInput Input);
public sealed record EveStaticCommandBurstBinding(int BuffId,string SelectedSourceId,string Operation,double Value,string State,IReadOnlyList<string> TargetKeys);
public sealed record EveStaticCommandBurstProjection(IReadOnlyList<EveStaticCommandBurstReceipt> Sources,IReadOnlyList<EveStaticCommandBurstBinding> Bindings)
{
    public string RuleVersion=>EveStaticCommandBurstContext.RuleVersion;
    public string Scope=>"assumed_reception_static_graph_not_range_fleet_eligibility_payment_or_runtime";
    public bool GrantsRuntimeAdmission=>false;
}

/// <summary>Explicit assumed recipients with frozen source fittings. No spatial or activation decisions.</summary>
public static class EveStaticCommandBurstContext
{
    public const string RuleVersion="static-command-burst-assumed-reception-v1";
    internal static void Validate(IReadOnlyList<EveStaticCommandBurstSource>? sources){
        if(sources is null)return;
        if(sources.Count>16||sources.Any(s=>s is null||string.IsNullOrWhiteSpace(s.SourceId)||s.SourceId.Length>160||s.Fit is null||string.IsNullOrWhiteSpace(s.ModuleId)||s.ModuleId.Length>160)
            ||sources.Select(s=>s.SourceId).Distinct(StringComparer.Ordinal).Count()!=sources.Count)
            throw new EngineException("STATIC_COMMAND_BURST_CONTEXT","Use at most16 distinct source identities, each with a complete fitting and module identity.");
    }
    internal static EveStaticCommandBurstProjection Apply(SdeStore store,DogmaGraph graph,IReadOnlyList<EveStaticCommandBurstSource> sources){
        Validate(sources);var receipts=new List<EveStaticCommandBurstReceipt>();var effects=new List<EffectState>();var origins=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var source in sources.OrderBy(s=>s.SourceId,StringComparer.Ordinal)){
            var input=EveCommandBurstSourceInputs.Compile(store,source.Fit,source.ModuleId,EveStaticCommandBurst.SourceDefinitions);
            receipts.Add(new(source.SourceId,input));
            foreach(var slot in input.Slots.Where(s=>s.BuffId!=0)){
                var definition=slot.Definition!;var id="static-burst-"+Wire.Hash(new{source.SourceId,slot.BuffId});origins[id]=source.SourceId;
                var selectors=definition.Selectors.Select(s=>new CommandBurstSelector(s.AttributeId,s.Domain=="item"?"ship":s.Domain,s.GroupId,s.RequiredSkillId)).ToArray();
                effects.Add(new(){Id=id,CauseId=id,SourceId=source.SourceId,AbilityId=source.ModuleId,TargetId="ship",RuleId=id,Channel=EffectChannel.CommandBurst,Percent=slot.Value,
                    CommandBurst=new(slot.BuffId,definition.AggregateMode,selectors){Operation=definition.Operation,Policy=RuleVersion}});
            }
        }
        var bindings=CommandBursts.Winners(effects).Select(e=>{
            var keys=e.CommandBurst!.Selectors.SelectMany(s=>CommandBursts.Targets(graph,s,e.CommandBurst).Select(t=>t.Id+"/"+s.AttributeId)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            return new EveStaticCommandBurstBinding(e.CommandBurst.BuffId,origins[e.Id],e.CommandBurst.Operation,e.Percent,keys.Length==0?"resolved_no_targets":"bound_to_graph",keys);
        }).OrderBy(b=>b.BuffId).ToArray();
        CommandBursts.Overlay(graph,effects);return new(receipts,bindings);
    }
}
