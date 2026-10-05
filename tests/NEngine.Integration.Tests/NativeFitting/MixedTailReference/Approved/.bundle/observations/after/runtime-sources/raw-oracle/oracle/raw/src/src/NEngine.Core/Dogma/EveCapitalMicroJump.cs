using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveCapitalMicroJump
{
    public const string RuleVersion="capital-mjd-native-source-v1";
    public static EveShipMicroJumpInput Compile(SdeStore store,EveFitRequest request,string id){
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==id).ToArray();
        if(string.IsNullOrWhiteSpace(id)||selected.Length!=1||selected[0] is not {Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null})
            throw new EngineException("CAPITAL_MJD_SELECTION","One inactive cold unmutated uncharged native capital microjump source required.");
        var item=selected[0];var type=store.Read("types",item.TypeId);var effectId=item.TypeId==83485?12126:4921;
        var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(store.Manifest.Source.BuildNumber!=3503375||!CapitalMicroJump.Type(item.TypeId)||SdeCompiler.Integer(type,"groupID")!=4769
            ||!type.GetProperty("published").GetBoolean()||defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=effectId)
            throw new EngineException("CAPITAL_MJD_SOURCE","Reviewed published capital microjump family and exact default effect required.");
        var calculator=new EveFitting(store);var analysis=calculator.Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("CAPITAL_MJD_FIT","Covered resource-valid capital fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
        var compiled=calculator.Compile(fit);var graph=compiled.ExportGraph().Graph;var node=graph.Items.Single(n=>n.Id=="module."+id);
        EveStaticMicroJump.Validate(graph,node,store.Read("dogmaEffects",effectId),true);
        var description=type.GetProperty("description").GetProperty("en").GetString()!;
        var field=effectId==12126;
        if(field?!description.Contains("up to 50 nearby non-capital ships",StringComparison.Ordinal)||!description.Contains("up to 4 additional capital ships",StringComparison.Ordinal)
                ||!description.Contains("all drones, fighters, probes and bombs",StringComparison.Ordinal)||!description.Contains("counted separately",StringComparison.Ordinal)
                ||!description.Contains("capsuleer-piloted ships",StringComparison.Ordinal)||!description.Contains("even those with active effects that would otherwise prevent their movement",StringComparison.Ordinal):
            !description.Contains("250km",StringComparison.Ordinal)||!description.Contains("maintains its direction and velocity",StringComparison.Ordinal)||!description.Contains("Warp scramblers",StringComparison.Ordinal))
            throw new EngineException("CAPITAL_MJD_SOURCE","Pinned displacement, passenger and interruption descriptions required.");
        var evaluator=new DogmaEvaluator(graph);
        foreach(var attribute in NativeShipMicroJump.Attributes(field,true))evaluator.Evaluate(node.Id,attribute);
        var traces=evaluator.Traces();var settings=NativeShipMicroJump.Settings(id,traces,field,true);
        if(!node.RequiredSkills.ContainsKey(83464)||(!field&&!node.RequiredSkills.ContainsKey(4385))||field&&(node.RequiredSkills.ContainsKey(4385)||traces[node.Id+"/1970"].Value!=1))
            throw new EngineException("CAPITAL_MJD_SOURCE","Direct capital prerequisite and field high-security restriction differ.");
        return new(compiled.Source,fit,id,item.TypeId,analysis.FitHash,settings,traces,description);
    }
}
