using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveEwarReceiver(bool OffensiveModifiersAllowed,double WebStrengthMultiplier,double PainterStrengthMultiplier,IReadOnlyList<string> AttributeKeys);

public sealed record EveEwarProjection(string InstanceId,int TypeId,int EffectId,string Kind,bool Active,double StrengthPercent,
    double CycleSeconds,double CapacitorPerCycle,double OptimalMeters,double FalloffMeters,int TargetAttributeId,int ResistanceAttributeId,IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>EveEwar.RuleVersion;
    public bool RuntimePolicySupported=>false;
    public string SyntheticRuntimePolicy=>RangedEffects.RuleVersion;
    public bool FullCombatSupported=>false;
    public string Scope=>"fitted_source_parameters_no_target_application_or_server_timing";
}

/// <summary>Current SDE imperative web/painter effects: source inputs only, never apply to the fitted source ship.</summary>
public static class EveEwar
{
    public const string RuleVersion="eve-targeted-ewar-input-v2";
    public static bool Recognized(int effectId)=>effectId is 6425 or 6426;
    public static void RequireStaticTargetPolicy(EveEwarProjection projection){
        // Effect6426 uses the same range, resistance and stacking semantics for both source groups.
        // The parameter projection remains separate from native paid execution.
        RequireTargetPolicy(projection);
    }
    public static void RequireTargetPolicy(EveEwarProjection projection){
        if((projection.EffectId,projection.Kind,projection.TargetAttributeId,projection.ResistanceAttributeId) is not
            ((6426,"webifier" or "stasisGrappler",37,2115) or (6425,"targetPainter",552,2114)))
            throw new EngineException("EVE_EWAR_TARGET_POLICY_UNVERIFIED","Source parameters are available, but this EWAR family's target range, stacking and runtime policy are not admitted.");
    }
    public static EveEwarReceiver Receiver(DogmaEvaluator evaluator)
    {
        double Read(int id,int? unit){var t=evaluator.Evaluate("ship",id);if(t.UnitId!=unit)throw new EngineException("EVE_EWAR_RECEIVER_UNIT",t.Key);return t.Value;}
        var offensive=Read(872,null);var web=Read(2115,108);var painter=Read(2114,108);
        if(offensive is not (0 or 1)||!double.IsFinite(web)||!double.IsFinite(painter)||web is <0 or >1||painter is <0 or >1)
            throw new EngineException("EVE_EWAR_RECEIVER_VALUE","Binary offensive immunity and strength multipliers in [0,1] required.");
        return new(offensive==0,web,painter,["ship/872","ship/2115","ship/2114"]);
    }
    static (int Group,int Skill,int Strength,int Target,int Resistance,string Kind,string Name) Kind(int effect,int group)=>effect switch{
        6425=>(379,19921,554,552,2114,"targetPainter","remoteTargetPaintFalloff"),
        6426 when group==1672=>(1672,3453,20,37,2115,"stasisGrappler","remoteWebifierFalloff"),
        6426=>(65,3435,20,37,2115,"webifier","remoteWebifierFalloff"),
        _=>throw new EngineException("EVE_EWAR_UNSUPPORTED","Only current webifier and target painter source inputs are bound.")
    };
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault)
    {
        var k=Kind(effect.GetProperty("_key").GetInt32(),module.GroupId);
        bool Number(string key,int expected)=>effect.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
        bool Flag(string key,bool expected)=>effect.TryGetProperty(key,out var v)&&v.ValueKind==(expected?JsonValueKind.True:JsonValueKind.False);
        if(!isDefault||module.CategoryId!=7||module.GroupId!=k.Group||!module.RequiredSkills.ContainsKey(k.Skill)
            ||!effect.TryGetProperty("name",out var name)||name.GetString()!=k.Name||!Number("effectCategoryID",2)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||!Number("rangeAttributeID",54)||!Number("falloffAttributeID",2044)||!Number("distribution",1)
            ||!Flag("rangeChance",false)||!Flag("electronicChance",false)||!Flag("propulsionChance",false)||!Flag("isAssistance",false)||!Flag("isOffensive",true)
            ||effect.TryGetProperty("modifierInfo",out var modifiers)&&(modifiers.ValueKind!=JsonValueKind.Array||modifiers.GetArrayLength()!=0)
            ||effect.TryGetProperty("resistanceAttributeID",out _)||effect.TryGetProperty("fittingUsageChanceAttributeID",out _))
            throw new EngineException("EVE_EWAR_METADATA","Targeted effect metadata differs from the current verified source binding.");
        foreach(var (id,unit,positive) in new[]{(k.Strength,124,false),(6,114,false),(73,101,true),(54,1,false),(2044,1,false),(2138,119,true)}){
            if(!module.Attributes.TryGetValue(id,out var value)||!double.IsFinite(value.Value)||(id!=k.Strength&&(positive?value.Value<=0:value.Value<0))
                ||!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit)
                throw new EngineException("EVE_EWAR_ATTRIBUTE",$"Explicit {module.Id}/{id} with unit {unit} required.");
        }
        if(module.Attributes[2138].Value!=k.Resistance||!graph.Definitions.TryGetValue(k.Resistance,out var resistance)||resistance.UnitId!=108)
            throw new EngineException("EVE_EWAR_RESISTANCE","Module must name the verified target resistance attribute via remoteResistanceID.");
    }
    public static EveEwarProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input,int effectId)
    {
        var k=Kind(effectId,module.GroupId);var keys=new List<string>();
        double Read(int attr,int unit){var trace=evaluator.Evaluate(module.Id,attr);if(trace.UnitId!=unit)throw new EngineException("EVE_EWAR_UNIT",trace.Key);keys.Add(trace.Key);return trace.Value;}
        var strength=Read(k.Strength,124);var cycle=Read(73,101)/1000;var cost=Read(6,114);var optimal=Read(54,1);var falloff=Read(2044,1);var resistance=Read(2138,119);
        if(!double.IsFinite(strength)||!double.IsFinite(cycle)||!double.IsFinite(cost)||!double.IsFinite(optimal)||!double.IsFinite(falloff)
            ||cycle<=0||cost<0||optimal<0||falloff<0||resistance!=k.Resistance||(effectId==6426?strength is < -100 or >=0:strength<=0))
            throw new EngineException("EVE_EWAR_VALUE","Invalid fitted targeted-effect parameters.");
        return new(input.Id,input.TypeId,effectId,k.Kind,input.Active,strength,cycle,cost,optimal,falloff,k.Target,k.Resistance,keys);
    }
}
