using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record BreacherLayerLoss(string Layer,double Before,double After,double AppliedHitpoints,double OverflowHitpoints);
public sealed record BreacherDamageResult(string RuleVersion,LayeredDefense Defense,double RequestedHitpoints,
    double ReceiverMultiplier,double ProtectedHitpoints,double OverkillHitpoints,IReadOnlyList<BreacherLayerLoss> Layers)
{
    public double AppliedHitpoints=>AttributeEvaluator.Finite(Layers.Sum(l=>l.AppliedHitpoints));
}

/// <summary>HP-only packet: ordinary damage-channel resonances never participate.</summary>
public static class BreacherDamage
{
    public const string RuleVersion="breacher-hp-only-v1";
    public static double BaseDamage(LayeredDefense defense,BreacherPodParameters parameters)
    {
        LayeredDamage.Validate(defense);
        if(parameters is null||parameters.DurationUs<=0||!double.IsFinite(parameters.DamageCapPerSecond)||parameters.DamageCapPerSecond<0
            ||!double.IsFinite(parameters.HpPercentagePerSecond)||parameters.HpPercentagePerSecond<0)
            throw new EngineException("BREACHER_PARAMETERS","Finite nonnegative damage cap/percentage and positive duration required.");
        var capacity=AttributeEvaluator.Finite(defense.Layers.Sum(l=>l.Capacity));
        return Math.Min(AttributeEvaluator.Finite(capacity*(parameters.HpPercentagePerSecond/100)),parameters.DamageCapPerSecond);
    }
    public static BreacherDamageResult Apply(LayeredDefense input,double amount,double receiverMultiplier=1)
    {
        LayeredDamage.Validate(input);
        if(!double.IsFinite(amount)||amount<0)throw new EngineException("BREACHER_DAMAGE","Finite nonnegative HP packet required.");
        if(!double.IsFinite(receiverMultiplier)||receiverMultiplier is <0 or >1)
            throw new EngineException("BREACHER_RECEIVER","Explicit finite receiver multiplier in [0,1] required.");
        var defense=Wire.Clone(input);var remaining=amount*receiverMultiplier;var losses=new List<BreacherLayerLoss>();
        if(!defense.Destroyed)for(var i=0;i<3;i++){
            var layer=defense.Layers[i];var applied=Math.Min(layer.Hitpoints,remaining);
            var after=Math.Max(0,layer.Hitpoints-applied);remaining=Math.Max(0,remaining-applied);
            defense.Layers[i]=layer with{Hitpoints=after};losses.Add(new(layer.Name,layer.Hitpoints,after,applied,remaining));
        }
        return new(RuleVersion,defense,amount,receiverMultiplier,amount*(1-receiverMultiplier),remaining,losses);
    }
}
