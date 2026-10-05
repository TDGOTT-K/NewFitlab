using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveDoomsdayParameters(DamageProfile Damage,long CycleUs,long DamageDelayUs,long ReactivationDelayUs,
    double CapacitorCostGJ,int FuelTypeId,double FuelQuantity,long ImmobilityDurationUs,long NoJumpOrCloakDurationUs,
    double EffectDeactivationDelayRaw,bool DisallowEarlyDeactivation,bool DisallowRepeatingActivation,
    bool EffectDisallowAutoRepeat,bool DisallowDocking,bool DisallowTethering,double SpeedFactorPercent,
    double SpeedFactorFloorPercent,double SiegeModeWarpStatus,double RangeIsFixed);
public sealed record EveDoomsdayInput(EveDataBinding Source,EveFitRequest Request,string FitHash,string ModuleId,int TypeId,int EffectId,
    EveDoomsdayParameters Parameters,ScriptNumber EffectiveRangeMeters,JsonElement EffectMetadata,string Description,
    IReadOnlyDictionary<string,DogmaTrace> Inputs,EveFittingGraphSnapshot Inactive)
{
    public string RuleVersion=>EveDoomsdayInputs.RuleVersion;
    public bool NativeBattleSupported=>false;
    public string Scope=>"fitted_targeted_doomsday_inputs_not_activation_or_server_timeline";
}

/// <summary>Four source-bound targeted families; geometry weapons and PANIC are not interchangeable.</summary>
public static class EveDoomsdayInputs
{
    public const string RuleVersion="targeted-doomsday-native-input-v1";
    public static EveDoomsdayInput Compile(SdeStore store,EveFitRequest request,string moduleId){
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1||selected[0] is not{Online:true,Active:false,Overheated:false,ChargeTypeId:null,Mutation:null}
            ||fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated))
            throw new EngineException("DOOMSDAY_SELECTION","One online inactive cold uncharged targeted doomsday and fixed cold fitting required.");
        var item=selected[0];var effectId=item.TypeId switch{24550=>4489,24552=>4490,24554=>4491,23674=>4492,_=>0};
        if(effectId==0)throw new EngineException("DOOMSDAY_FAMILY_UNSUPPORTED","Only four reviewed targeted doomsday sources are compiled; lance/reaper/cone/transport/PANIC require their own rules.");
        var type=store.Read("types",item.TypeId);var effect=store.Read("dogmaEffects",effectId);
        var expected=effectId switch{4489=>"superWeaponAmarr",4490=>"superWeaponCaldari",4491=>"superWeaponGallente",_=>"superWeaponMinmatar"};
        var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(store.Manifest.Source.BuildNumber!=3503375||SdeCompiler.Integer(type,"groupID")!=588||!type.GetProperty("published").GetBoolean()
            ||defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=effectId||effect.GetProperty("name").GetString()!=expected
            ||SdeCompiler.Integer(effect,"effectCategoryID")!=2||SdeCompiler.Integer(effect,"durationAttributeID")!=73||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6
            ||effect.TryGetProperty("modifierInfo",out _)||!effect.GetProperty("isOffensive").GetBoolean()||effect.GetProperty("isAssistance").GetBoolean())
            throw new EngineException("DOOMSDAY_METADATA","Pinned targeted module/default-effect metadata required.");
        var calculator=new EveFitting(store);var analysis=calculator.Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("DOOMSDAY_FIT","Covered resource-valid inactive fitting required."){Issues=[..analysis.Errors,..analysis.Warnings]};
        var compiled=calculator.Compile(fit);var snapshot=compiled.ExportGraph();var graph=DogmaGraphCopy.Copy(snapshot.Graph);var source="module."+moduleId;
        var ids=new[]{6,73,114,116,117,118,669,713,714,1579,1839,2427,2428,906,1014,2343,2354,20,2266,852,2430};
        foreach(var id in ids)if(!graph.Definitions.ContainsKey(id)){
            var d=store.Read("dogmaAttributes",id);graph.Definitions[id]=new(id,d.GetProperty("name").GetString()!,d.TryGetProperty("unitID",out var unit)?unit.GetInt32():null,
                d.TryGetProperty("defaultValue",out var value)?value.GetDouble():null,d.GetProperty("stackable").GetBoolean());
        }
        var evaluator=new DogmaEvaluator(graph);var inputs=new Dictionary<string,DogmaTrace>(StringComparer.Ordinal);var native=graph.Items.Single(i=>i.Id==source);
        double Read(int id,int? unit,bool explicitValue=true){
            if(explicitValue&&!native.Attributes.ContainsKey(id))throw new EngineException("DOOMSDAY_INPUT","Explicit source attribute required: "+id);
            var t=evaluator.Evaluate(source,id);if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("DOOMSDAY_INPUT","Finite source input with expected unit required: "+id);inputs[t.Key]=t;return t.Value;
        }
        long Time(int id,bool zero=false){var value=Read(id,101)*1000;if(value<(zero?0:1)||value>3_600_000_000||value!=Math.Truncate(value))throw new EngineException("DOOMSDAY_INPUT","Bounded integral microsecond duration required.");return (long)value;}
        bool Flag(int id,int? unit){var value=Read(id,unit);if(value is not(0 or 1))throw new EngineException("DOOMSDAY_INPUT","Boolean source flag required.");return value==1;}
        var damage=new DamageProfile(Read(114,113,false),Read(116,113,false),Read(117,113,false),Read(118,113,false));
        if(new[]{damage.Em,damage.Explosive,damage.Kinetic,damage.Thermal}.Any(v=>v<0)||damage.Em+damage.Explosive+damage.Kinetic+damage.Thermal<=0)
            throw new EngineException("DOOMSDAY_INPUT","Nonnegative sourced damage with a positive total required.");
        var cycle=Time(73);var delay=Time(1839);var reactivation=Time(669,true);var cap=Read(6,114);var fuelType=Read(713,116);var fuel=Read(714,138);
        if(cap<0||fuel<=0||fuel>1e9||fuelType<=0||fuelType>int.MaxValue||fuelType!=Math.Truncate(fuelType)||delay>cycle)
            throw new EngineException("DOOMSDAY_INPUT","Valid capacitor, fuel and separate cycle/damage-delay source values required.");
        var parameters=new EveDoomsdayParameters(damage,cycle,delay,reactivation,cap,(int)fuelType,fuel,Time(2428),Time(2427),Read(1579,null),
            Flag(906,null),Flag(1014,137),effect.GetProperty("disallowAutoRepeat").GetBoolean(),Flag(2354,137),Flag(2343,137),Read(20,124),Read(2266,124),Read(852,null),Read(2430,null));
        // No rangeAttributeID and no sourced targeting rule: do not interpret absent range as zero/infinite/lock range.
        return new(compiled.Source,fit,compiled.FitHash,moduleId,item.TypeId,effectId,parameters,new(ScriptValueState.unknown,null,"TARGETED_DOOMSDAY_RANGE_RULE_UNVERIFIED"),
            effect.Clone(),type.GetProperty("description").GetProperty("en").GetString()!,inputs,snapshot);
    }
    public static void Verify(SdeStore store,EveDoomsdayInput input){
        if(Wire.Hash(Compile(store,input.Request,input.ModuleId))!=Wire.Hash(input))throw new EngineException("DOOMSDAY_BINDING","Doomsday input differs from retained fitting and pinned source.");
    }
}
