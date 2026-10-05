using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveBeamDoomsdayParameters(DamageProfile DamageAttributesHP,long CycleUs,long WarningDurationUs,
    long DamageDurationUs,long DamageCycleTimeUs,long ReactivationDelayUs,double CapacitorCostGJ,int FuelTypeId,double FuelQuantity,
    double SourceRangeMeters,double DamageRadiusMeters,double DamageSignatureRadiusMeters,int PointTargetingCode,int AoeShapeCode,bool RangeIsFixed,
    double EnergyNeutralizationRadiusMeters,double EnergyNeutralizationAmountGJ,double EnergyNeutralizationSignatureRadiusMeters,int EnergyNeutralizationResistanceAttributeId,
    long ImmobilityDurationUs,long NoJumpOrCloakDurationUs,bool DisallowEarlyDeactivation,bool DisallowRepeatingActivation,bool EffectDisallowAutoRepeat,
    bool DisallowDocking,bool DisallowTethering,bool DisallowInEmpireSpace,double SpeedFactorPercent,double SpeedFactorFloorPercent,double SiegeModeWarpStatus):IPulsedDoomsdayParameters;
public sealed record EveBeamDoomsdayInput(EveDataBinding Source,EveFitRequest Request,string FitHash,string ModuleId,int TypeId,int EffectId,
    string Family,EveBeamDoomsdayParameters Parameters,ScriptNumber FirstDamageOffsetUs,ScriptNumber DamagePulseCount,
    JsonElement EffectMetadata,string Description,IReadOnlyDictionary<string,DogmaTrace> Inputs,EveFittingGraphSnapshot Inactive)
{
    public string RuleVersion=>EveBeamDoomsdayInputs.RuleVersion;
    public bool NativeBattleSupported=>false;
    public bool GeometryRuleVerified=>false;
    public bool EnergyNeutralizationApplicationVerified=>false;
    public string Scope=>"fitted_lance_reaper_source_parameters_not_geometry_or_runtime";
}

/// <summary>Shared fitted-source compiler for static lance and sweeping reaper families.</summary>
public static class EveBeamDoomsdayInputs
{
    public const string RuleVersion="beam-doomsday-native-input-v1";
    public static EveBeamDoomsdayInput Compile(SdeStore store,EveFitRequest request,string moduleId){
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1||selected[0] is not{Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null}
            ||fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated))throw new EngineException("BEAM_DOOMSDAY_SELECTION","One online inactive cold uncharged beam and fixed cold fitting required.");
        var item=selected[0];var effectId=item.TypeId switch{40631 or 41439 or 41440 or 41441=>6472,40632 or 41442 or 41443 or 41444=>6201,_=>0};
        if(effectId==0)throw new EngineException("BEAM_DOOMSDAY_FAMILY_UNSUPPORTED","Only reviewed lance/reaper families; targeted, cone, transport, disruptive lance and PANIC require separate sources.");
        var type=store.Read("types",item.TypeId);var effect=store.Read("dogmaEffects",effectId);
        var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(store.Manifest.Source.BuildNumber!=3503375||SdeCompiler.Integer(type,"groupID")!=588||!type.GetProperty("published").GetBoolean()
            ||defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=effectId||SdeCompiler.Integer(effect,"effectCategoryID")!=1
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=73||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6
            ||effect.TryGetProperty("modifierInfo",out _)||!effect.GetProperty("isOffensive").GetBoolean()||effect.GetProperty("isAssistance").GetBoolean())
            throw new EngineException("BEAM_DOOMSDAY_METADATA","Pinned beam default-effect metadata required.");
        var calculator=new EveFitting(store);var analysis=calculator.Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("BEAM_DOOMSDAY_FIT","Covered resource-valid inactive fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
        var compiled=calculator.Compile(fit);var snapshot=compiled.ExportGraph();var graph=DogmaGraphCopy.Copy(snapshot.Graph);var source="module."+moduleId;
        var reader=new EveDoomsdayAttributeReader(store,graph,source,"BEAM_DOOMSDAY_INPUT");
        double Read(int id,int? unit)=>reader.Read(id,unit);
        double Nonnegative(int id,int unit,bool positive=false)=>reader.Nonnegative(id,unit,positive);
        long Time(int id,bool zero=false)=>reader.Time(id,zero);
        int Integer(int id,int? unit)=>reader.Integer(id,unit);
        bool Flag(int id,int? unit)=>reader.Flag(id,unit);
        var damage=new DamageProfile(Nonnegative(114,113),Nonnegative(116,113),Nonnegative(117,113),Nonnegative(118,113));
        if(damage.Em+damage.Explosive+damage.Kinetic+damage.Thermal<=0)throw new EngineException("BEAM_DOOMSDAY_INPUT","Positive typed damage source required.");
        var p=new EveBeamDoomsdayParameters(damage,Time(73),Time(2262),Time(2264),Time(2265),Time(669,true),Nonnegative(6,114),Integer(713,116),Nonnegative(714,138,true),
            Nonnegative(54,1,true),Nonnegative(2263,1,true),Nonnegative(552,1,true),Integer(2269,null),Integer(2429,null),Flag(2430,null),
            Nonnegative(2259,1,true),Nonnegative(2260,114),Nonnegative(2261,1,true),Integer(2609,119),Time(2428),Time(2427),
            Flag(906,null),Flag(1014,137),effect.GetProperty("disallowAutoRepeat").GetBoolean(),Flag(2354,137),Flag(2343,137),Flag(1074,137),Read(20,124),Read(2266,124),Read(852,null));
        var code=effectId==6472?1:2;
        if(p.PointTargetingCode!=code||p.AoeShapeCode!=code||!p.RangeIsFixed||p.WarningDurationUs+p.DamageDurationUs>p.CycleUs||p.DamageCycleTimeUs>p.DamageDurationUs||p.FuelQuantity>1e9)
            throw new EngineException("BEAM_DOOMSDAY_INPUT","Family geometry codes, separate clocks or fuel source inconsistent.");
        _=store.Read("dogmaAttributes",p.EnergyNeutralizationResistanceAttributeId);
        return new(compiled.Source,fit,compiled.FitHash,moduleId,item.TypeId,effectId,effectId==6472?"lance":"reaper",p,
            new(ScriptValueState.unknown,null,"BEAM_FIRST_DAMAGE_ANCHOR_UNVERIFIED"),new(ScriptValueState.unknown,null,"BEAM_PULSE_ENDPOINTS_UNVERIFIED"),
            effect.Clone(),type.GetProperty("description").GetProperty("en").GetString()!,reader.Inputs,snapshot);
    }
    public static void Verify(SdeStore store,EveBeamDoomsdayInput input){
        if(Wire.Hash(Compile(store,input.Request,input.ModuleId))!=Wire.Hash(input))throw new EngineException("BEAM_DOOMSDAY_BINDING","Beam source differs from retained fitting and pinned source.");
    }
}
