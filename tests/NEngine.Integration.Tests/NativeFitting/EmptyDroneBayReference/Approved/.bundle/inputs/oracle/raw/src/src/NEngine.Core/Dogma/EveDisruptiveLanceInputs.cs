using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveDisruptiveLanceParameters(DamageProfile DamageAttributesHP,long CycleUs,long WarningDurationUs,
    long DamageDurationUs,long DamageCycleTimeUs,long ReactivationDelayUs,double CapacitorCostGJ,int FuelTypeId,double FuelQuantity,
    double SourceRangeMeters,double DamageRadiusMeters,double DamageSignatureRadiusMeters,int PointTargetingCode,int AoeShapeCode,bool RangeIsFixed,
    double EnergyNeutralizationRadiusMeters,double EnergyNeutralizationAmountGJ,double EnergyNeutralizationSignatureRadiusMeters,int EnergyNeutralizationResistanceAttributeId,
    long ImmobilityDurationUs,long NoJumpOrCloakDurationUs,bool DisallowEarlyDeactivation,bool DisallowRepeatingActivation,bool EffectDisallowAutoRepeat,
    bool DisallowDocking,bool DisallowTethering,ScriptNumber DisallowInEmpireSpace,double SpeedFactorPercent,double SpeedFactorFloorPercent,double SiegeModeWarpStatus):IPulsedDoomsdayParameters;
public sealed record EveDisruptiveLanceInput(EveDataBinding Source,EveFitRequest Request,string FitHash,string ModuleId,int TypeId,int EffectId,
    string Family,EveDisruptiveLanceParameters Parameters,ScriptNumber FirstDamageOffsetUs,ScriptNumber DamagePulseCount,
    long AppliedDbuffDurationUs,bool RequiresActiveSiegeModule,bool FittedDisallowCloaking,ScriptNumber RemoteRepairPercent,JsonElement CloakEffectMetadata,JsonElement SiegeRequirementMetadata,JsonElement EffectMetadata,string Description,IReadOnlyDictionary<string,DogmaTrace> Inputs,EveFittingGraphSnapshot Inactive)
{
    public string RuleVersion=>EveDisruptiveLanceInputs.RuleVersion;
    public bool NativeBattleSupported=>false;
    public bool GeometryRuleVerified=>false;
    public bool EnergyNeutralizationApplicationVerified=>false;
    public string Scope=>"fitted_disruptive_lance_source_not_dbuff_binding_or_runtime";
}

/// <summary>Disruptive source retains distinct siege, fitted cloak and unresolved DBuff facts.</summary>
public static class EveDisruptiveLanceInputs
{
    public const string RuleVersion="disruptive-lance-native-input-v1";
    public static EveDisruptiveLanceInput Compile(SdeStore store,EveFitRequest request,string moduleId){
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1||selected[0] is not{Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null}
            ||fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated))throw new EngineException("DISRUPTIVE_LANCE_SELECTION","One online inactive cold uncharged beam and fixed cold fitting required.");
        var item=selected[0];var effectId=item.TypeId is >=77398 and <=77401?11691:0;
        if(effectId==0)throw new EngineException("DISRUPTIVE_LANCE_FAMILY_UNSUPPORTED","Only four reviewed disruptive lance sources are accepted.");
        var type=store.Read("types",item.TypeId);var effect=store.Read("dogmaEffects",effectId);
        var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(store.Manifest.Source.BuildNumber!=3503375||SdeCompiler.Integer(type,"groupID")!=588||!type.GetProperty("published").GetBoolean()
            ||defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=effectId||SdeCompiler.Integer(effect,"effectCategoryID")!=1
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=73||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6
            ||effect.TryGetProperty("modifierInfo",out _)||!effect.GetProperty("isOffensive").GetBoolean()||effect.GetProperty("isAssistance").GetBoolean())
            throw new EngineException("DISRUPTIVE_LANCE_METADATA","Pinned beam default-effect metadata required.");
        var calculator=new EveFitting(store);var analysis=calculator.Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("DISRUPTIVE_LANCE_FIT","Covered resource-valid inactive fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
        var compiled=calculator.Compile(fit);var snapshot=compiled.ExportGraph();var graph=DogmaGraphCopy.Copy(snapshot.Graph);var source="module."+moduleId;
        var reader=new EveDoomsdayAttributeReader(store,graph,source,"DISRUPTIVE_LANCE_INPUT");
        double Read(int id,int? unit)=>reader.Read(id,unit);
        double Nonnegative(int id,int unit,bool positive=false)=>reader.Nonnegative(id,unit,positive);
        long Time(int id,bool zero=false)=>reader.Time(id,zero);
        int Integer(int id,int? unit)=>reader.Integer(id,unit);
        bool Flag(int id,int? unit)=>reader.Flag(id,unit);
        var damage=new DamageProfile(Nonnegative(114,113),Nonnegative(116,113),Nonnegative(117,113),Nonnegative(118,113));
        if(damage.Em+damage.Explosive+damage.Kinetic+damage.Thermal<=0)throw new EngineException("DISRUPTIVE_LANCE_INPUT","Positive typed damage source required.");
        var p=new EveDisruptiveLanceParameters(damage,Time(73),Time(2262),Time(2264),Time(2265),Time(669,true),Nonnegative(6,114),Integer(713,116),Nonnegative(714,138,true),
            Nonnegative(54,1,true),Nonnegative(2263,1,true),Nonnegative(552,1,true),Integer(2269,null),Integer(2429,null),Flag(2430,null),
            Nonnegative(2259,1,true),Nonnegative(2260,114),Nonnegative(2261,1,true),Integer(2609,119),Time(2428),Time(2427),
            Flag(906,null),Flag(1014,137),effect.GetProperty("disallowAutoRepeat").GetBoolean(),Flag(2354,137),Flag(2343,137),new(ScriptValueState.unknown,null,"DISRUPTIVE_EMPIRE_RULE_NOT_SOURCED"),Read(20,124),Read(2266,124),Read(852,null));
        var code=1;
        if(p.PointTargetingCode!=code||p.AoeShapeCode!=code||!p.RangeIsFixed||p.WarningDurationUs+p.DamageDurationUs>p.CycleUs||p.DamageCycleTimeUs>p.DamageDurationUs||p.FuelQuantity>1e9)
            throw new EngineException("DISRUPTIVE_LANCE_INPUT","Family geometry codes, separate clocks or fuel source inconsistent.");
        _=store.Read("dogmaAttributes",p.EnergyNeutralizationResistanceAttributeId);
        var cloak=store.Read("dogmaEffects",11714);
        var modifier=cloak.GetProperty("modifierInfo").EnumerateArray().ToArray();
        if(!SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==11714)
            ||SdeCompiler.Integer(cloak,"effectCategoryID")!=0||modifier.Length!=1
            ||modifier[0].GetProperty("domain").GetString()!="shipID"||modifier[0].GetProperty("func").GetString()!="ItemModifier"
            ||SdeCompiler.Integer(modifier[0],"modifiedAttributeID")!=2454||SdeCompiler.Integer(modifier[0],"modifyingAttributeID")!=5425
            ||SdeCompiler.Integer(modifier[0],"operation")!=2)
            throw new EngineException("DISRUPTIVE_LANCE_METADATA","Pinned fitted-cloak modifier required.");
        var siege=Flag(5426,137);var fittedCloak=Flag(5425,137);
        if(!siege||!fittedCloak)throw new EngineException("DISRUPTIVE_LANCE_INPUT","Native siege and fitted cloak flags required.");
        return new(compiled.Source,fit,compiled.FitHash,moduleId,item.TypeId,effectId,"disruptive_lance",p,
            new(ScriptValueState.unknown,null,"BEAM_FIRST_DAMAGE_ANCHOR_UNVERIFIED"),new(ScriptValueState.unknown,null,"BEAM_PULSE_ENDPOINTS_UNVERIFIED"),
            Time(5412),siege,fittedCloak,new(ScriptValueState.unknown,null,"DISRUPTIVE_DBUFF_BINDING_NOT_SOURCED"),cloak.Clone(),store.Read("dogmaAttributes",5426).Clone(),effect.Clone(),type.GetProperty("description").GetProperty("en").GetString()!,reader.Inputs,snapshot);
    }
    public static void Verify(SdeStore store,EveDisruptiveLanceInput input){
        if(Wire.Hash(Compile(store,input.Request,input.ModuleId))!=Wire.Hash(input))throw new EngineException("DISRUPTIVE_LANCE_BINDING","Beam source differs from retained fitting and pinned source.");
    }
}
