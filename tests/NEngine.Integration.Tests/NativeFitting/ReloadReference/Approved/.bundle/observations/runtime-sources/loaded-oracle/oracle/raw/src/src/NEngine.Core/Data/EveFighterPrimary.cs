using NEngine.Core.Dogma;

namespace NEngine.Core.Data;

public sealed record EveFighterPrimaryResult(int BuildNumber,string SourceSha256,int TypeId,int MaximumMembers,double PerMemberDamage,DamageProfile Profile,
    double CycleSeconds,double OptimalMeters,FighterAttackSettings Settings,double PerMemberNominalDps,double FullSquadronNominalDps,
    IReadOnlyList<SdeValue> Inputs,IReadOnlyList<int> UnappliedEffects,FighterAttackResult? Application)
{
    public string RuleVersion=>"bare-fighter-primary-v1";
    public string Verification=>"official_base_inputs_with_reference_checked_application";
    public string Scope=>"bare_primary_weapon_without_skills_carrier_modules_other_abilities_or_server_timing";
    public bool CompleteFitSupported=>false;
    public bool FullCombatSupported=>false;
}

public static class EveFighterPrimary
{
    public static EveFighterPrimaryResult Analyze(SdeStore store,int id,FighterEngagement? engagement=null)
    {
        var type=store.Read("types",id);var group=SdeCompiler.Integer(type,"groupID");
        if(group is not (1652 or 1653)||!type.GetProperty("published").GetBoolean())
            throw new EngineException("EVE_FIGHTER_PRIMARY","Only published ship-launched light/heavy fighter primary weapons are supported.");
        var effects=SdeCompiler.Array(store.Read("typeDogma",id),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).ToArray();
        if(!effects.Contains(6465))throw new EngineException("EVE_FIGHTER_PRIMARY","Fighter lacks the supported attack-M primary effect; other ability families are not interchangeable.");
        var effect=store.Read("dogmaEffects",6465);
        if(SdeCompiler.Integer(effect,"durationAttributeID")!=2233||SdeCompiler.Integer(effect,"rangeAttributeID")!=2236
            ||SdeCompiler.Integer(effect,"falloffAttributeID")!=2237||SdeCompiler.Integer(effect,"effectCategoryID")!=2||effect.GetProperty("rangeChance").GetBoolean())
            throw new EngineException("EVE_FIGHTER_PRIMARY","Primary effect metadata differs from the supported rule.");
        var inputs=new List<SdeValue>();
        double Read(int attribute,int? unit){
            var value=store.Attribute(id,attribute);
            if(value.UnitId!=unit||value.Value<0)throw new EngineException("EVE_FIGHTER_VALUE","Unexpected unit or negative explicit fighter parameter: "+attribute);
            inputs.Add(value);return value.Value;
        }
        var count=Read(2215,null);
        if(count is <1 or >12||count!=Math.Floor(count))throw new EngineException("EVE_FIGHTER_VALUE","Invalid maximum member count.");
        var multiplier=Read(2226,104);
        var damage=new DamageVector(Read(2227,113),Read(2230,113),Read(2229,113),Read(2228,113)).Scale(multiplier);
        var seconds=Read(2233,101)/1000;
        if(seconds<=0||damage.Total<=0)throw new EngineException("EVE_FIGHTER_VALUE","Positive fighter cycle and damage required.");
        var optimal=Read(2236,1);var falloff=Read(2237,1);
        var settings=new FighterAttackSettings(new(Read(2234,1),Read(2235,10),FighterAttackMath.Exponent(Read(2231,null),Read(2232,null))),falloff);
        FighterAttackMath.Validate(settings);
        if(engagement?.Members>count)throw new EngineException("EVE_FIGHTER_MEMBERS","Requested members exceed official squadron size.");
        var applied=engagement is null?null:FighterAttackMath.Apply(settings,damage.Total,optimal,engagement);
        return new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,id,(int)count,damage.Total,new(damage.Em,damage.Explosive,damage.Kinetic,damage.Thermal),
            seconds,optimal,settings,damage.Total/seconds,damage.Total*count/seconds,inputs,effects.Where(e=>e!=6465).ToArray(),applied);
    }
}
