using NEngine.Core.Data;
namespace NEngine.Core.Dogma;

public sealed record EveDazhInput(EveDataBinding Source,int TypeId,bool Published,DazhPulseSettings Pulse,
    LayeredDefense Defense,double SignatureRadiusMeters,double PhysicalRadiusMeters,double ShieldRechargeSeconds,
    IReadOnlyList<SdeValue> Attributes,IReadOnlyList<int> UnimplementedEffects)
{
    public string RuleVersion=>EveDazhLocus.RuleVersion;
    public bool NativeBattleSupported=>false;
    public string Scope=>"source_bound_npc_body_and_pulse_kernel_explicit_phase_and_stabilization_hypothesis_no_npc_combat_or_permanent_region_buffs";
}
public static class EveDazhLocus
{
    public const string RuleVersion="eve-dazh-locus-input-v1";
    public static EveDazhInput Compile(SdeStore store,int typeId,long firstPulseAtUs,string stabilizationPolicy){
        var type=store.Read("types",typeId);
        if(typeId!=52693||SdeCompiler.Integer(type,"groupID")!=4033)
            throw new EngineException("EVE_DAZH_TYPE","Dazh Liminality Locus 52693 required; wreckage 53300 is not the emitting structure.");
        var pulse=new DazhPulseSettings(firstPulseAtUs,stabilizationPolicy);DazhLocus.Validate(pulse);
        var values=new List<SdeValue>();
        double Read(int attr,int unit,bool defaults=false){var v=store.Attribute(typeId,attr,defaults);
            if(v.UnitId!=unit||!double.IsFinite(v.Value)||v.Value<0)throw new EngineException("EVE_DAZH_ATTRIBUTE","Source value and expected unit required: "+attr);
            values.Add(v);return v.Value;}
        DefenseLayer Layer(string name,int hp,int em,int ex,int kin,int therm){var capacity=Read(hp,113);return new(name,capacity,capacity,new(Read(em,108,true),Read(ex,108,true),Read(kin,108,true),Read(therm,108,true)));}
        var body=new LayeredDefense(LayeredDamage.RuleVersion,[Layer("shield",263,271,272,273,274),Layer("armor",265,267,268,269,270),Layer("hull",9,113,111,109,110)]);LayeredDamage.Validate(body);
        var signature=Read(552,1);var recharge=Read(479,101)/1000;var radius=type.GetProperty("radius").GetDouble();
        if(signature<=0||recharge<=0||!double.IsFinite(radius)||radius<=0)throw new EngineException("EVE_DAZH_ATTRIBUTE","Positive body geometry and recharge required.");
        var effects=SdeCompiler.Array(store.Read("typeDogma",typeId),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).Order().ToArray();
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,RuleVersion),typeId,type.GetProperty("published").GetBoolean(),pulse,body,signature,radius,recharge,values,effects);
    }
    public static void Verify(SdeStore store,EveDazhInput input){
        if(Wire.Hash(Compile(store,input.TypeId,input.Pulse.FirstPulseAtUs,input.Pulse.StabilizationPolicy))!=Wire.Hash(input))
            throw new EngineException("EVE_DAZH_BINDING","NPC body, unsupported effects or pulse profile differs from its retained source.");
    }
}
