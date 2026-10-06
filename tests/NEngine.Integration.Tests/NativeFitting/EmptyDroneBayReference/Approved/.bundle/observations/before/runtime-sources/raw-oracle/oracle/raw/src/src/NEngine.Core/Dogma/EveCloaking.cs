using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCloakingInput(EveDataBinding Source,string FitHash,string ModuleId,int TypeId,bool Online,int InstalledCloaks,
    CloakingSettings Settings,double? FittedScanResolutionMultiplier,IReadOnlyDictionary<string,DogmaTrace> Inputs)
{
    public int ActivationEffectId { get; init; }
    public string RuleVersion=>EveCloaking.RuleVersion;
    public bool NativeBattleSupported=>true;
    public string Scope=>"source_bound_module_cloak_parameters_native_battle_requires_explicit_point_contact_policy";
}

public static class EveCloaking
{
    public const string RuleVersion="eve-fitted-cloaking-input-v2";
    public static EveCloakingInput Compile(SdeStore store,EveFitRequest fit,string moduleId){
        var input=fit.Items.SingleOrDefault(i=>i.Id==moduleId)??throw new EngineException("EVE_CLOAK_ID","Select an installed cloaking device.");
        var type=store.Read("types",input.TypeId);
        if(SdeCompiler.Integer(type,"groupID")!=330||!type.GetProperty("published").GetBoolean()||input.ChargeTypeId is not null||input.Overheated||input.Active)
            throw new EngineException("EVE_CLOAK_INPUT","Published, unscripted, cold, inactive cloak input required; activation belongs to the lifecycle.");
        var defaults=SdeCompiler.Array(store.Read("typeDogma",input.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(defaults.Length!=1)throw new EngineException("EVE_CLOAK_EFFECT","One default cloak effect required.");
        var effectId=SdeCompiler.Integer(defaults[0],"effectID");var effect=store.Read("dogmaEffects",effectId);
        var name=effectId switch{607=>"cloaking",5945=>"cloakingPrototype",980=>"cloakingWarpSafe",_=>throw new EngineException("EVE_CLOAK_EFFECT","Unsupported cloak activation effect.")};
        var modifiers=SdeCompiler.Array(effect,"modifierInfo").ToArray();
        if(SdeCompiler.Integer(effect,"effectCategoryID")!=1||effect.GetProperty("name").GetString()!=name
            ||effect.GetProperty("isWarpSafe").GetBoolean()!=(effectId==980)||effect.GetProperty("isOffensive").GetBoolean()
            ||modifiers.Length!=1||Wire.Hash(modifiers[0])!=Wire.Hash(new EveWarpTargetRule("shipID","ItemModifier",306,37,4).Metadata()))
            throw new EngineException("EVE_CLOAK_EFFECT","Source effect differs from the admitted speed and warp binding.");
        var snapshot=new EveFitting(store).Compile(fit).ExportGraph();var graph=snapshot.Graph;
        var module=graph.Items.Single(i=>i.Id=="module."+moduleId);var ship=graph.Items.Single(i=>i.Id=="ship");
        if(effectId==980){
            var restrictions=module.Attributes.Where(p=>graph.Definitions[p.Key].Name.StartsWith("canFitShipGroup",StringComparison.Ordinal)||graph.Definitions[p.Key].Name.StartsWith("canFitShipType",StringComparison.Ordinal)).ToArray();
            if(restrictions.Length==0||!restrictions.Any(p=>p.Value.Value==(graph.Definitions[p.Key].Name.StartsWith("canFitShipGroup",StringComparison.Ordinal)?ship.GroupId:ship.TypeId)))
                throw new EngineException("EVE_CLOAK_HULL","Covert cloak requires a source-declared hull group or type; ordinary cloaks have no such restriction.");
        }
        var e=new DogmaEvaluator(graph);var traces=new Dictionary<string,DogmaTrace>();
        double Read(int attr,int unit){
            if(!module.Attributes.ContainsKey(attr))throw new EngineException("EVE_CLOAK_ATTRIBUTE","Explicit source cloak attribute required: "+attr);
            var t=e.Evaluate(module.Id,attr);
            if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_CLOAK_ATTRIBUTE","Unexpected source unit or value: "+attr);
            traces.Add(t.Key,t);return t.Value;
        }
        var settings=new CloakingSettings(moduleId,input.TypeId,effectId==980,Read(306,109),Read(560,101)/1000,Read(669,101)/1000,Read(3118,3));
        Cloaking.Validate(settings);
        var effects=SdeCompiler.Array(store.Read("typeDogma",input.TypeId),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).ToArray();
        double? scan=effects.Contains(854)?Read(565,109):null;
        return new(snapshot.Source,snapshot.FitHash,moduleId,input.TypeId,input.Online,graph.Items.Count(i=>i.CategoryId==7&&i.GroupId==330),settings,scan,traces){ActivationEffectId=effectId};
    }
    public static void Verify(SdeStore store,EveFitRequest fit,EveCloakingInput input){
        if(Wire.Hash(Compile(store,fit,input.ModuleId))!=Wire.Hash(input))throw new EngineException("EVE_CLOAK_BINDING","Cloak parameters differ from their retained fit or source.");
    }
}
