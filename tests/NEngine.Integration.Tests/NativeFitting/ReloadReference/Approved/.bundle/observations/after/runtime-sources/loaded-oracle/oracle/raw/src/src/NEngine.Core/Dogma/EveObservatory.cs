using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveObservatoryInput(EveDataBinding Source,int TypeId,ObservatorySettings Settings,
    LayeredDefense Defense,double SignatureRadiusMeters,double ShieldRechargeSeconds,double VolumeCubicMeters,int AnchoringSkillTypeId,int AnchoringLevel,
    IReadOnlyList<SdeValue> Attributes)
{
    public string RuleVersion=>EveObservatory.RuleVersion;
    public bool NativeBattleSupported=>true;
    public bool CurrentLifetimeVerified=>false;
    public string Scope=>"source_bound_body_and_native_battle_requires_explicit_single_system_deployment_and_lifetime_policy";
    public IReadOnlyList<string> BehaviorSources=>[
        "https://www.eveonline.com/news/view/patch-notes-version-19-05",
        "https://www.eveonline.com/news/view/mobile-observatories-available-now",
        "https://wiki.eveuniversity.org/Mobile_structures#Mobile_Observatory"];
}
public static class EveObservatory
{
    public const string RuleVersion="eve-mobile-observatory-input-v2";
    public static EveObservatoryInput Compile(SdeStore store,int typeId,string lifetimePolicy){
        var type=store.Read("types",typeId);
        if(typeId!=58904||SdeCompiler.Integer(type,"groupID")!=4107||!type.GetProperty("published").GetBoolean())
            throw new EngineException("EVE_OBSERVATORY_TYPE","Published Mobile Observatory required; QA and Dazh structures have different behavior.");
        var values=new List<SdeValue>();
        double Read(int attr,int? unit,bool declaredDefault=false){
            var v=store.Attribute(typeId,attr,declaredDefault);
            if(v.UnitId!=unit||!double.IsFinite(v.Value)||v.Value<0)throw new EngineException("EVE_OBSERVATORY_ATTRIBUTE","Explicit source unit and nonnegative value required: "+attr);
            values.Add(v);return v.Value;
        }
        DefenseLayer Layer(string name,int hp,int em,int ex,int kin,int therm){
            var capacity=Read(hp,113);return new(name,capacity,capacity,new(Read(em,108,true),Read(ex,108,true),Read(kin,108,true),Read(therm,108,true)));
        }
        var defense=new LayeredDefense(LayeredDamage.RuleVersion,[Layer("shield",263,271,272,273,274),Layer("armor",265,267,268,269,270),Layer("hull",9,113,111,109,110)]);
        LayeredDamage.Validate(defense);var signature=Read(552,1);var recharge=Read(479,101)/1000;
        var skill=Read(182,116);var level=Read(277,null);var volume=type.GetProperty("volume").GetDouble();
        if(skill!=11584||level!=3||signature<=0||recharge<=0||!double.IsFinite(volume)||volume is <=0 or >1e9)throw new EngineException("EVE_OBSERVATORY_ATTRIBUTE","Expected sourced Anchoring III and positive body parameters.");
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,RuleVersion),typeId,Observatories.Settings(lifetimePolicy),defense,signature,recharge,volume,(int)skill,(int)level,values);
    }
    public static void Verify(SdeStore store,EveObservatoryInput input){
        if(Wire.Hash(Compile(store,input.TypeId,input.Settings.LifetimePolicy))!=Wire.Hash(input))
            throw new EngineException("EVE_OBSERVATORY_BINDING","Observatory body or timing differs from its declared source policy.");
    }
}
