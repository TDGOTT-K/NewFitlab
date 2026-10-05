using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

// Source input compiler. Battle admission additionally requires the explicit NativeShipMicroJump experiment.
public sealed record EveShipMicroJumpInput(EveDataBinding Source,EveFitRequest Request,string ModuleId,int TypeId,
    string FitHash,ShipMicroJumpSettings Settings,IReadOnlyDictionary<string,DogmaTrace> Inputs,string Description)
{
    public string RuleVersion=>CapitalMicroJump.Type(TypeId)?EveCapitalMicroJump.RuleVersion:Settings.Group is null?EveShipMicroJump.RuleVersion:EveGroupMicroJump.RuleVersion;
    public int EffectId=>TypeId==83485?12126:Settings.Group is null?4921:6208;
    public string Scope=>"native_inputs_not_runtime_admission";
}
public static class EveShipMicroJump
{
    public const string RuleVersion="ship-mjd-native-inputs-v1";
    public static EveShipMicroJumpInput Compile(SdeStore store,EveFitRequest input,string moduleId){
        var fit=Wire.Clone(input);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1)
            throw new EngineException("SHIP_MJD_SELECTION","Exactly one stable module identity required.");
        var item=selected[0];
        if(item is null||!item.Online||item.Active||item.Overheated||item.ChargeTypeId is not null)
            throw new EngineException("SHIP_MJD_SELECTION","Select an online inactive cold uncharged ship micro jump drive.");
        var type=store.Read("types",item.TypeId);var effect=store.Read("dogmaEffects",4921);
        if(store.Manifest.Source.BuildNumber!=3503375||SdeCompiler.Integer(type,"groupID")!=1189||!type.GetProperty("published").GetBoolean()
            ||!SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==4921&&e.GetProperty("isDefault").GetBoolean())
            ||effect.GetProperty("name").GetString()!="microJumpDrive"||SdeCompiler.Integer(effect,"effectCategoryID")!=1
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=73||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6||effect.TryGetProperty("modifierInfo",out _))
            throw new EngineException("SHIP_MJD_METADATA","Pinned published ship microjump source metadata required.");
        var skillEffect=store.Read("dogmaEffects",4923);var modifiers=SdeCompiler.Array(skillEffect,"modifierInfo").ToArray();
        if(new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat","isOffensive","isAssistance","isWarpSafe"}
            .Any(k=>!effect.TryGetProperty(k,out var value)||value.ValueKind!=System.Text.Json.JsonValueKind.False)
            ||SdeCompiler.Integer(skillEffect,"effectCategoryID")!=0||modifiers.Length!=1
            ||modifiers[0].GetProperty("domain").GetString()!="shipID"||modifiers[0].GetProperty("func").GetString()!="LocationRequiredSkillModifier"
            ||SdeCompiler.Integer(modifiers[0],"skillTypeID")!=4385||SdeCompiler.Integer(modifiers[0],"modifiedAttributeID")!=73
            ||SdeCompiler.Integer(modifiers[0],"modifyingAttributeID")!=66||SdeCompiler.Integer(modifiers[0],"operation")!=6)
            throw new EngineException("SHIP_MJD_METADATA","Native activation flags and skill duration selector differ.");
        var description=type.GetProperty("description").GetProperty("en").GetString()!;
        if(!description.Contains("100km",StringComparison.Ordinal)||!description.Contains("maintains its direction and velocity",StringComparison.Ordinal)||!description.Contains("Warp scramblers",StringComparison.Ordinal))
            throw new EngineException("SHIP_MJD_DESCRIPTION","Pinned displacement, preserved motion and interruption description required.");
        var analysis=new EveFitting(store).Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("SHIP_MJD_FIT","Covered resource-valid fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
        var traces=new Dictionary<string,DogmaTrace>();
        double Read(int attribute,int unit){var key="module."+moduleId+"/"+attribute;
            if(!analysis.Attributes.TryGetValue(key,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("SHIP_MJD_INPUT","Explicit finite native input with expected unit required: "+key);
            traces.Add(key,t);return t.Value;}
        var settings=new ShipMicroJumpSettings(100000,checked((long)Math.Round(Read(73,101)*1000)),Read(6,114),checked((long)Math.Round(Read(669,101)*1000)),Read(973,105));
        ShipMicroJump.ValidateSettings(settings);
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion),fit,moduleId,item.TypeId,analysis.FitHash,settings,traces,description);
    }
    public static void Verify(SdeStore store,EveShipMicroJumpInput input){
        if(Wire.Hash(CapitalMicroJump.Type(input.TypeId)?EveCapitalMicroJump.Compile(store,input.Request,input.ModuleId):input.Settings.Group is null?Compile(store,input.Request,input.ModuleId):EveGroupMicroJump.Compile(store,input.Request,input.ModuleId))!=Wire.Hash(input))throw new EngineException("SHIP_MJD_BINDING","Ship microjump inputs differ from retained native request.");
    }
}
