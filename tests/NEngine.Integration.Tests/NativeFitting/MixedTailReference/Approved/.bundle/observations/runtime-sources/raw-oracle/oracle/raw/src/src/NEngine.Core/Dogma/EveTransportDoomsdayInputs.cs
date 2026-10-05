using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveTransportDoomsdayParameters(long CycleUs,long WarningDurationUs,long ReactivationDelayUs,
    double CapacitorCostGJ,int FuelTypeId,double FuelQuantity,double SourceRangeMeters,double SourceSphereRadiusMeters,
    int PointTargetingCode,int AoeShapeCode,bool RangeIsFixed,
    double EnergyNeutralizationRadiusMeters,double EnergyNeutralizationAmountGJ,double EnergyNeutralizationSignatureRadiusMeters,int EnergyNeutralizationResistanceAttributeId,
    long ImmobilityDurationUs,long NoJumpOrCloakDurationUs,bool DisallowEarlyDeactivation,bool DisallowRepeatingActivation,bool EffectDisallowAutoRepeat,
    bool DisallowDocking,bool DisallowTethering,ScriptNumber DisallowInEmpireSpace,double SpeedFactorPercent,double SpeedFactorFloorPercent,double SiegeModeWarpStatus);
public sealed record EveTransportDoomsdayInput(EveDataBinding Source,EveFitRequest Request,string FitHash,string ModuleId,int TypeId,int EffectId,
    string Family,EveTransportDoomsdayParameters Parameters,ScriptNumber NativeTransportOffsetUs,long DescribedCapitalWarpRestrictionDurationUs,
    JsonElement EffectMetadata,string Description,IReadOnlyDictionary<string,DogmaTrace> Inputs,EveFittingGraphSnapshot Inactive)
{
    public string RuleVersion=>EveTransportDoomsdayInputs.RuleVersion;
    public bool NativeBattleSupported=>false;
    public bool GeometryRuleVerified=>false;
    public bool EnergyNeutralizationApplicationVerified=>false;
    public bool ReceiverRuleVerified=>false;
    public string CapitalRestrictionDurationSource=>"pinned_module_english_description_not_attribute_or_effect_binding";
    public string Scope=>"fitted_transport_source_parameters_not_geometry_receivers_or_runtime";
}

/// <summary>Fitted transport source compiler; source clocks do not certify transport or receiver rules.</summary>
public static class EveTransportDoomsdayInputs
{
    public const string RuleVersion="transport-doomsday-native-input-v1";
    public static EveTransportDoomsdayInput Compile(SdeStore store,EveFitRequest request,string moduleId){
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1||selected[0] is not{Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null}
            ||fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated))throw new EngineException("TRANSPORT_DOOMSDAY_SELECTION","One online inactive cold uncharged transport module and fixed cold fitting required.");
        var item=selected[0];var effectId=item.TypeId==40634?6474:0;
        if(effectId==0)throw new EngineException("TRANSPORT_DOOMSDAY_FAMILY_UNSUPPORTED","Only the reviewed transportation field family; other families require their own source compiler.");
        var type=store.Read("types",item.TypeId);var effect=store.Read("dogmaEffects",effectId);
        var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(store.Manifest.Source.BuildNumber!=3503375||SdeCompiler.Integer(type,"groupID")!=588||!type.GetProperty("published").GetBoolean()
            ||defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=effectId||SdeCompiler.Integer(effect,"effectCategoryID")!=1
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=73||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6
            ||effect.TryGetProperty("modifierInfo",out _)||!effect.GetProperty("isOffensive").GetBoolean()||effect.GetProperty("isAssistance").GetBoolean())
            throw new EngineException("TRANSPORT_DOOMSDAY_METADATA","Pinned transport default-effect metadata required.");
        var calculator=new EveFitting(store);var analysis=calculator.Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("TRANSPORT_DOOMSDAY_FIT","Covered resource-valid inactive fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
        var compiled=calculator.Compile(fit);var snapshot=compiled.ExportGraph();var graph=DogmaGraphCopy.Copy(snapshot.Graph);var source="module."+moduleId;
        var reader=new EveDoomsdayAttributeReader(store,graph,source,"TRANSPORT_DOOMSDAY_INPUT");
        double Read(int id,int? unit)=>reader.Read(id,unit);
        double Nonnegative(int id,int unit,bool positive=false)=>reader.Nonnegative(id,unit,positive);
        long Time(int id,bool zero=false)=>reader.Time(id,zero);
        int Integer(int id,int? unit)=>reader.Integer(id,unit);
        bool Flag(int id,int? unit)=>reader.Flag(id,unit);
        var p=new EveTransportDoomsdayParameters(Time(73),Time(2262),Time(669,true),Nonnegative(6,114),Integer(713,116),Nonnegative(714,138,true),
            Nonnegative(54,1,true),Nonnegative(2279,1,true),Integer(2269,null),Integer(2429,null),Flag(2430,null),
            Nonnegative(2259,1,true),Nonnegative(2260,114),Nonnegative(2261,1,true),Integer(2609,119),Time(2428),Time(2427),
            Flag(906,null),Flag(1014,137),effect.GetProperty("disallowAutoRepeat").GetBoolean(),Flag(2354,137),Flag(2343,137),
            new(ScriptValueState.unknown,null,"TRANSPORT_EMPIRE_RULE_NOT_SOURCED"),Read(20,124),Read(2266,124),Read(852,null));
        if(p.PointTargetingCode!=1||p.AoeShapeCode!=4||p.RangeIsFixed||p.WarningDurationUs>p.CycleUs||p.FuelQuantity>1e9)
            throw new EngineException("TRANSPORT_DOOMSDAY_INPUT","Projected sphere maximum-range codes, separate clocks or fuel source inconsistent.");
        var description=type.GetProperty("description").GetProperty("en").GetString()!;
        if(!description.Contains("unable to transport capital sized ships",StringComparison.Ordinal)
            ||!description.Contains("prevent them from warping for 60 seconds",StringComparison.Ordinal))
            throw new EngineException("TRANSPORT_DOOMSDAY_METADATA","Pinned described capital restriction required; no inferred duration.");
        _=store.Read("dogmaAttributes",p.EnergyNeutralizationResistanceAttributeId);
        return new(compiled.Source,fit,compiled.FitHash,moduleId,item.TypeId,effectId,"transport",p,
            new(ScriptValueState.unknown,null,"TRANSPORT_EXECUTION_ANCHOR_UNVERIFIED"),60_000_000,
            effect.Clone(),description,reader.Inputs,snapshot);
    }

    public static void Verify(SdeStore store,EveTransportDoomsdayInput input){
        if(Wire.Hash(Compile(store,input.Request,input.ModuleId))!=Wire.Hash(input))throw new EngineException("TRANSPORT_DOOMSDAY_BINDING","Transport source differs from retained fitting and pinned source.");
    }
}
