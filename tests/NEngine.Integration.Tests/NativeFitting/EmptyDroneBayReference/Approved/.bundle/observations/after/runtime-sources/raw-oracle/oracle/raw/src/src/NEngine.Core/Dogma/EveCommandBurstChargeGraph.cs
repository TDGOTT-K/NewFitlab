using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCommandBurstChargeGraphInput(EveDataBinding Source,string BaseFitHash,string ChangedFitHash,
    string ModuleId,int DestinationChargeTypeId,EveChargeGraphPatch Patch,EveCommandBurstInput Before,EveCommandBurstInput After,
    IReadOnlyList<string> ChangedAttributes,string BeforeTracesHash,string AfterTracesHash)
{
    public string RuleVersion {get;init;}=EveCommandBurstChargeGraph.RuleVersion;
    public string Scope {get;init;}="source_preparation_only_no_runtime_charge_exchange";
}

public static class EveCommandBurstChargeGraph
{
    public const string RuleVersion="command-burst-charge-graph-v1";
    public static EveCommandBurstChargeGraphInput Compile(SdeStore store,EveFitRequest fit,string moduleId,int chargeTypeId)
    {
        var item=fit.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(item is null||!item.Online||item.Active||item.Overheated||item.Mutation is not null||item.ChargeTypeId is null)
            throw new EngineException("COMMAND_BURST_SELECTION","Cold inactive loaded native source required.");
        EveCommandBurst.Effect(item.TypeId);
        // Reject a missing consumer before compiling either fit; this is independent of fitting errors.
        EveCommandBurst.ChargeGroup(chargeTypeId);
        // Source certification is independent of patch equivalence; neither grants runtime exchange.
        var before=EveCommandBurst.Compile(store,fit,moduleId);
        var changed=Wire.Clone(fit) with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{ChargeTypeId=chargeTypeId}:Wire.Clone(i)).ToList()};
        var after=EveCommandBurst.Compile(store,changed,moduleId);
        var proof=EveChargeGraph.Prepare(store,fit,moduleId,chargeTypeId,compiled=>{
            var analysis=compiled.Analysis;
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
                throw new EngineException("COMMAND_BURST_CHARGE_GRAPH_COVERAGE","Both complete legal source fittings required.");
        });
        return new(proof.Before.Source,proof.Before.FitHash,proof.After.FitHash,moduleId,chargeTypeId,proof.Patch,before,after,
            proof.ChangedAttributes,proof.Before.ExportGraph().BaseTracesHash,proof.After.ExportGraph().BaseTracesHash);
    }
    public static EveCommandBurstChargeGraphInput Verify(SdeStore store,EveFitRequest fit,EveCommandBurstChargeGraphInput input)
    {
        if(input is null||input.ModuleId is null||input.DestinationChargeTypeId<=0)
            throw new EngineException("COMMAND_BURST_CHARGE_GRAPH_INPUT","Complete source substitution input required.");
        var expected=Compile(store,fit,input.ModuleId,input.DestinationChargeTypeId);
        if(Wire.Hash(expected)!=Wire.Hash(input))
            throw new EngineException("COMMAND_BURST_CHARGE_GRAPH_MISMATCH","Source, patch, policy, parameters or full fitted traces differ from recompilation.");
        return expected;
    }
}
