using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeVorton
{
    public const string Policy="native-vorton-primary-centered-all-other-seeded-experiment-v1";
    public static bool Is(AbilityState ability)=>ability.Vorton?.NativeReceiverRequired==true;
    public static (double Range,VortonSettings Settings) Read(string id,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        double Value(int attribute,int? unit){
            var key="module."+id+"/"+attribute;
            if(!traces.TryGetValue(key,out var t)||t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value)||t.Value<=0)
                throw new EngineException("NATIVE_VORTON_BINDING","Positive sourced Vorton parameter required: "+key);
            return t.Value;
        }
        var count=Value(3037,null);var range=Value(54,1);
        if(count!=Math.Truncate(count)||count is <1 or >32||range>1e9)throw new EngineException("NATIVE_VORTON_BINDING","Bounded source range and integer total target count required.");
        var settings=new VortonSettings(Value(3036,1),(int)count-1,"all_other_ships",new(Value(654,1),Value(653,10),Value(1353,null))){NativeReceiverRequired=true};
        VortonSystem.Validate(settings);return(range,settings);
    }
    public static void Evaluate(ShipState ship,DogmaEvaluator evaluator){
        foreach(var a in ship.Abilities.Where(Is))foreach(var id in new[]{54,3036,3037,654,653,1353})evaluator.Evaluate("module."+a.Id,id);
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces,DogmaGraph? graph=null){
        graph??=binding.Snapshot.Graph;
        var native=ship.Abilities.Where(a=>graph.Items.Any(i=>i.Id=="module."+a.Id&&i.GroupId==4060)).ToArray();
        if(native.Length==0?binding.VortonPolicy is not null:binding.VortonPolicy!=Policy)
            throw new EngineException("NATIVE_VORTON_POLICY","Explicit native selection experiment policy required.");
        foreach(var a in ship.Abilities.Where(a=>Is(a)||native.Contains(a))){
            if(!native.Contains(a)||!Is(a)||a.Mechanism!="vorton"||a.Turret is not null||a.MissileApplication is not null
                ||binding.ActivationCosts is null||!binding.ActivationCosts.TryGetValue(a.Id,out var cost)||cost.EffectId!=8037||cost.AttributeId!=6)
                throw new EngineException("NATIVE_VORTON_BINDING","Native Vorton ability, source module and activation metadata must agree.");
            var expected=Read(a.Id,traces);
            if(a.Range!=expected.Range||a.Vorton!=expected.Settings)throw new EngineException("NATIVE_VORTON_BINDING","Vorton parameters differ from retained source.");
        }
    }
    public static string? TargetFailure(ShipState source,ShipState primary,IReadOnlyList<ShipState> ships,VortonSettings settings){
        if(!settings.NativeReceiverRequired)return null;
        foreach(var target in ships.Where(s=>s.Id!=source.Id&&DroneSystem.InSpace(s)&&(s.Id==primary.Id||(s.Position-primary.Position).Length()<=settings.ArcRadiusMeters))){
            if(target.Capabilities?.SignatureRadiusMeters is null)return "TARGET_SIGNATURE_REQUIRED";
            if(target.Capabilities.VortonReceiverTrace is null)return "VORTON_NATIVE_RECEIVER_REQUIRED";
            VortonReceiver.Validate(target.Capabilities.VortonReceiverTrace);
        }
        return null;
    }
}
