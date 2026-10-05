using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Anti-fighter missile reception is separate from geometry and damage-layer resonances.</summary>
public static class FighterMissileReceiver
{
    public const int AttributeId=2189;
    public static void ValidateSource(DogmaEvaluator evaluator,string item){
        var trace=evaluator.Evaluate(item,2170);
        if(trace.UnitId!=119||trace.Value!=AttributeId||trace.Origin=="declared_dogma_default")
            throw new EngineException("FIGHTER_MISSILE_RECEIVER_BINDING","Explicit source attribute 2170 must bind receiver 2189.");
    }
    public static DogmaTrace Evaluate(DogmaEvaluator evaluator,string item){
        var trace=evaluator.Evaluate(item,AttributeId);
        if(trace.AttributeId!=AttributeId||trace.Name!="fighterAbilityAntiFighterMissileResistance"||trace.UnitId!=108)
            throw new EngineException("FIGHTER_MISSILE_RECEIVER","Pinned receiver attribute name and unit required.");
        Validate(trace.Value);return trace;
    }
    public static void Validate(double value){
        if(!double.IsFinite(value)||value<0||value>1)throw new EngineException("FIGHTER_MISSILE_RECEIVER","Explicit receiver multiplier in [0,1] required.");
    }
    public static FighterAttackResult Apply(FighterAttackResult result,DogmaTrace trace){
        Validate(trace.Value);
        return result with{ReceiverTrace=trace,DamageBeforeLayers=AttributeEvaluator.Finite(result.AppliedBeforeResistances*trace.Value)};
    }
}
