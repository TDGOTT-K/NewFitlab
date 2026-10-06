using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Dedicated Vorton reception, applied after signature/speed and before damage layers.</summary>
public static class VortonReceiver
{
    public const int AttributeId=6186;
    public static DogmaTrace Evaluate(DogmaEvaluator evaluator,string item)
    {
        var trace=evaluator.Evaluate(item,AttributeId);
        Validate(trace);
        return trace;
    }
    public static void Validate(DogmaTrace trace)
    {
        if(trace.AttributeId!=AttributeId||trace.Name!="chainLightningDamageResistance"||trace.UnitId!=108
            ||!double.IsFinite(trace.Value)||trace.Value<0||trace.Value>1)
            throw new EngineException("VORTON_RECEIVER","Sourced Vorton damage multiplier in [0,1] required.");
    }
}
