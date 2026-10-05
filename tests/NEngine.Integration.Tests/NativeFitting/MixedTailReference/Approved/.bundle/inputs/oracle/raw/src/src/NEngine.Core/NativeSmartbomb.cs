using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeSmartbomb
{
    public const string Policy="native-smartbomb-point-radius-pulse-first-v1";
    public static bool Manages(NativeMotionBinding binding,string id)=>binding.ActivationCosts.GetValueOrDefault(id)?.EffectId==38;
    public static void Evaluate(NativeMotionBinding binding,DogmaEvaluator evaluator)
    {
        foreach(var id in binding.ActivationCosts.Keys.Where(id=>Manages(binding,id)))foreach(var attribute in EveSmartbomb.Attributes)evaluator.Evaluate("module."+id,attribute);
    }
    public static EveSmartbombProjection Read(AbilityState a,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        var p=EveSmartbomb.Read(traces,"module."+a.Id,a.Id,0);
        var expected=DamageVector.From(p.VolleyDamage,a.DamageProfile??throw new EngineException("NATIVE_SMARTBOMB_BINDING","Typed smartbomb damage required."));
        foreach(var (actual,wanted) in new[]{(p.Components.Em,expected.Em),(p.Components.Explosive,expected.Explosive),(p.Components.Kinetic,expected.Kinetic),(p.Components.Thermal,expected.Thermal)})
            if(Math.Abs(actual-wanted)>1e-9*Math.Max(1,p.VolleyDamage))throw new EngineException("NATIVE_SMARTBOMB_BINDING","Dynamic smartbomb damage composition is unsupported.");
        return p;
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship)
    {
        var modules=binding.Snapshot.Graph.Items.Where(i=>i.GroupId==72&&i.CategoryId==7).ToArray();
        var abilities=ship.Abilities.Where(a=>Manages(binding,a.Id)).ToArray();
        if(abilities.Length==0?binding.SmartbombPolicy is not null:binding.SmartbombPolicy!=Policy)throw new EngineException("NATIVE_SMARTBOMB_POLICY","Explicit smartbomb geometry and interception policy required.");
        if(ship.Abilities.Any(a=>modules.Any(m=>m.Id=="module."+a.Id)&&!Manages(binding,a.Id)))throw new EngineException("NATIVE_SMARTBOMB_BINDING","Smartbomb cannot be relabelled as another activation.");
        var evaluator=new DogmaEvaluator(binding.Snapshot.Graph);Evaluate(binding,evaluator);var traces=evaluator.Traces();
        foreach(var a in abilities){
            if(!modules.Any(m=>m.Id=="module."+a.Id)||binding.ActivationCosts[a.Id].AttributeId!=6||a.Mechanism!="pulse"||a.AmmoPerActivation!=0||a.Turret is not null||a.MissileApplication is not null||a.Effects.Count!=0||a.ReloadSettings is not null)
                throw new EngineException("NATIVE_SMARTBOMB_BINDING","Ammo-free untargeted smartbomb pulse required.");
            var p=Read(a,traces);
            if(p.VolleyDamage!=a.Damage||checked((long)Math.Round(p.CycleSeconds*1e6))!=a.CycleUs||p.RadiusMeters!=a.Range)
                throw new EngineException("NATIVE_SMARTBOMB_BINDING","Smartbomb baseline differs from retained graph.");
        }
    }
}
