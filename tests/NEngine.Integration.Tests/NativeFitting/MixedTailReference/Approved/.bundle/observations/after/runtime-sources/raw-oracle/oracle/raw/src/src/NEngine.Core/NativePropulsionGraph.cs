using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Prospective native module parameters, sampled only when a propulsion cycle is paid.</summary>
public static class NativePropulsionGraph
{
    public static void Evaluate(NativeMotionBinding binding,DogmaEvaluator evaluator){
        foreach(var (id,p) in binding.Propulsion){
            foreach(var attribute in new[]{796,567,20,73})evaluator.Evaluate("module."+id,attribute);
            if(p.Kind=="microwarpdrive")evaluator.Evaluate("module."+id,554);
        }
    }
    static double Read(string id,int attribute,int unit,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(!traces.TryGetValue("module."+id+"/"+attribute,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value))
            throw new EngineException("NATIVE_PROPULSION_BINDING","Explicit native propulsion parameter with correct unit required.");
        return t.Value;
    }
    public static PropulsionSettings Parameters(string id,string kind,IReadOnlyDictionary<string,DogmaTrace> traces){
        var p=new PropulsionSettings(kind,Read(id,796,2,traces),Read(id,567,125,traces),Read(id,20,124,traces),kind=="microwarpdrive"?Read(id,554,124,traces):0);
        PropulsionSystem.Validate(p);return p;
    }
    public static long Cycle(string id,IReadOnlyDictionary<string,DogmaTrace> traces){
        var ms=Read(id,73,101,traces);if(ms is <1 or >3600000)throw new EngineException("NATIVE_PROPULSION_CYCLE","Bounded propulsion duration required.");
        return checked((long)Math.Round(ms*1000));
    }
}
