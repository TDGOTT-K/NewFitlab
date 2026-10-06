using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveGroupMicroJump
{
    public const string RuleVersion="mjfg-native-source-v1";
    public static EveShipMicroJumpInput Compile(SdeStore store,EveFitRequest request,string id){
        var fit=Wire.Clone(request);var item=fit.Items.SingleOrDefault(i=>i.Id==id);
        if(item is not {Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null})throw new EngineException("MJFG_SELECTION","Cold uncharged unmutated inactive generator required.");
        var type=store.Read("types",item.TypeId);var effect=store.Read("dogmaEffects",6208);
        if(store.Manifest.Source.BuildNumber!=3503375||SdeCompiler.Integer(type,"groupID")!=1533||!type.GetProperty("published").GetBoolean()
            ||!SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==6208&&e.GetProperty("isDefault").GetBoolean())
            ||effect.GetProperty("name").GetString()!="microJumpPortalDrive"||effect.GetProperty("guid").GetString()!="effects.MicroJumpFieldEngage"
            ||SdeCompiler.Integer(effect,"effectCategoryID")!=1||SdeCompiler.Integer(effect,"durationAttributeID")!=73||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6
            ||effect.TryGetProperty("modifierInfo",out _)||!effect.GetProperty("isOffensive").GetBoolean()
            ||new[]{"disallowAutoRepeat","isAssistance","isWarpSafe","rangeChance","electronicChance","propulsionChance"}.Any(k=>effect.GetProperty(k).GetBoolean()))
            throw new EngineException("MJFG_SOURCE","Pinned MJFG source metadata differs.");
        var description=type.GetProperty("description").GetProperty("en").GetString()!;
        if(!description.Contains("up to 24 nearby ships",StringComparison.Ordinal)||!description.Contains("retain their movement direction and velocity",StringComparison.Ordinal))throw new EngineException("MJFG_SOURCE","Required source description differs.");
        var calculator=new EveFitting(store);var analysis=calculator.Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))throw new EngineException("MJFG_FIT","Resource-valid covered native fit required."){Issues=[..analysis.Errors,..analysis.Warnings]};
        var graph=calculator.Compile(fit).ExportGraph().Graph;var e=new DogmaEvaluator(graph);
        foreach(var attribute in NativeShipMicroJump.GroupAttributes)e.Evaluate("module."+id,attribute);
        var traces=e.Traces();var settings=NativeShipMicroJump.Settings(id,traces,true);
        var node=graph.Items.Single(n=>n.Id=="module."+id);
        if(!node.RequiredSkills.ContainsKey(4385)||traces["module."+id+"/1970"].Value!=1)throw new EngineException("MJFG_SOURCE","Required microjump skill and high-security restriction missing.");
        return new(calculator.Compile(fit).Source,fit,id,item.TypeId,analysis.FitHash,settings,traces,description);
    }
}
