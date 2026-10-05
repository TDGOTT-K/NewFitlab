using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveEnergyProjection(string InstanceId,int TypeId,int EffectId,string Operation,bool Active,
    double AmountGj,double CycleSeconds,double CapacitorPerCycle,double OptimalMeters,double FalloffMeters,
    int TargetResistanceAttributeId,IReadOnlyList<string> AttributeKeys)
{
    public bool NosOverride { get; init; }
    public string Condition=>Operation=="nosferatu"&&!NosOverride?"source_amount_lower":"always";
    public string RuleVersion=>EveEnergy.RuleVersion;
    public double NominalGjPerSecond=>AttributeEvaluator.Finite(AmountGj/CycleSeconds);
    public bool FullCombatSupported=>false;
    public string Scope=>"fitted_source_parameters_no_target_condition_distance_application_or_delivery_timing";
}

/// <summary>Official module inputs; does not infer Nosferatu conditions or a server delivery policy.</summary>
public static class EveEnergy
{
    public const string RuleVersion="eve-energy-input-v2";
    public static bool Recognized(int id)=>id is 6184 or 6187 or 6197;
    static (int Group,int Amount,int Unit,int Resistance,string Operation,string Name) Kind(int id)=>id switch{
        6184=>(67,90,120,2116,"transmit","shipModuleRemoteCapacitorTransmitter"),
        6187=>(71,97,114,2045,"neutralize","energyNeutralizerFalloff"),
        6197=>(68,90,120,2045,"nosferatu","energyNosferatuFalloff"),
        _=>throw new EngineException("EVE_ENERGY_UNSUPPORTED","Unbound energy effect.")
    };
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault)
    {
        var k=Kind(effect.GetProperty("_key").GetInt32());
        bool Number(string key,int expected)=>effect.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
        bool Flag(string key,bool expected)=>effect.TryGetProperty(key,out var v)&&v.ValueKind==(expected?JsonValueKind.True:JsonValueKind.False);
        if(!isDefault||module.CategoryId!=7||module.GroupId!=k.Group||!module.RequiredSkills.ContainsKey(3423)
            ||!effect.TryGetProperty("name",out var name)||name.GetString()!=k.Name
            ||!Number("effectCategoryID",2)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||!Number("rangeAttributeID",54)||!Number("falloffAttributeID",2044)||!Number("resistanceAttributeID",k.Resistance)
            ||!Flag("isAssistance",k.Operation=="transmit")||!Flag("isOffensive",k.Operation!="transmit")
            ||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat"}.Any(key=>!Flag(key,false))
            ||effect.TryGetProperty("modifierInfo",out var mods)&&(mods.ValueKind!=JsonValueKind.Array||mods.GetArrayLength()!=0)
            ||effect.TryGetProperty("fittingUsageChanceAttributeID",out _))
            throw new EngineException("EVE_ENERGY_METADATA","Energy effect differs from the admitted source binding.");
        foreach(var (id,unit,positive) in new[]{(k.Amount,k.Unit,true),(73,101,true),(6,114,false),(54,1,false),(2044,1,false)}){
            if(!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit)
                throw new EngineException("EVE_ENERGY_ATTRIBUTE","Invalid energy attribute unit.");
            // Small transmitters omit falloff; use only the official zero default, retaining its trace.
            var value=module.Attributes.TryGetValue(id,out var input)?input.Value:id==2044&&definition.DefaultValue==0?0:double.NaN;
            if(!double.IsFinite(value)||(positive?value<=0:value<0))
                throw new EngineException("EVE_ENERGY_ATTRIBUTE","Missing or invalid energy input: "+module.Id+"/"+id);
        }
        if(k.Operation!="neutralize"&&(!module.Attributes.TryGetValue(2138,out var resistance)||resistance.Value!=k.Resistance
            ||!graph.Definitions.TryGetValue(2138,out var reference)||reference.UnitId!=119))
            throw new EngineException("EVE_ENERGY_RESISTANCE","Energy module must name its admitted target resistance.");
        if(!graph.Definitions.TryGetValue(k.Resistance,out var target)||target.UnitId!=108)
            throw new EngineException("EVE_ENERGY_RESISTANCE","Invalid target resistance definition.");
    }
    public static EveEnergyProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input,int effectId)
    {
        var k=Kind(effectId);var keys=new List<string>();
        double Read(int id,int unit){var t=evaluator.Evaluate(module.Id,id);if(t.UnitId!=unit)throw new EngineException("EVE_ENERGY_UNIT",t.Key);keys.Add(t.Key);return t.Value;}
        var amount=Read(k.Amount,k.Unit);var cycle=Read(73,101)/1000;var cost=Read(6,114);var optimal=Read(54,1);var falloff=Read(2044,1);
        if(new[]{amount,cycle,cost,optimal,falloff}.Any(x=>!double.IsFinite(x))||amount<=0||cycle<=0||cost<0||optimal<0||falloff<0)
            throw new EngineException("EVE_ENERGY_VALUE","Invalid fitted energy inputs.");
        if(k.Operation!="neutralize"&&Read(2138,119)!=k.Resistance)
            throw new EngineException("EVE_ENERGY_RESISTANCE","Modified resistance reference is unsupported.");
        var nosOverride=k.Operation=="nosferatu"?Read(1945,137):0;
        if(nosOverride is not (0 or 1))throw new EngineException("EVE_ENERGY_OVERRIDE","Boolean NOS override required.");
        return new(input.Id,input.TypeId,effectId,k.Operation,input.Active,amount,cycle,cost,optimal,falloff,k.Resistance,keys){NosOverride=nosOverride==1};
    }
}
