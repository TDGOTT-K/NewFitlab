using NEngine.Core.Dogma;
using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record DamageVector([property: JsonRequired] double Em, [property: JsonRequired] double Explosive,
    [property: JsonRequired] double Kinetic, [property: JsonRequired] double Thermal)
{
    public double Total => AttributeEvaluator.Finite(Em + Explosive + Kinetic + Thermal);
    public static DamageVector Zero => new(0,0,0,0);
    public DamageVector Scale(double f) => new(Em*f,Explosive*f,Kinetic*f,Thermal*f);
    public DamageVector Multiply(DamageVector r) => new(Em*r.Em,Explosive*r.Explosive,Kinetic*r.Kinetic,Thermal*r.Thermal);
    public static DamageVector operator +(DamageVector a,DamageVector b) => new(a.Em+b.Em,a.Explosive+b.Explosive,a.Kinetic+b.Kinetic,a.Thermal+b.Thermal);
    public void Validate()
    {
        if(new[]{Em,Explosive,Kinetic,Thermal}.Any(x=>!double.IsFinite(x)||x<0))
            throw new EngineException("DAMAGE_VECTOR","Four finite nonnegative components required.");
        _=Total;
    }
    public static DamageVector From(double amount,DamageProfile profile)
    {
        var p=profile.Normalize();var result=new DamageVector(p.Em,p.Explosive,p.Kinetic,p.Thermal).Scale(amount);
        result.Validate();return result;
    }
}
public sealed record DefenseLayer([property: JsonRequired] string Name,[property: JsonRequired] double Capacity,
    [property: JsonRequired] double Hitpoints,[property: JsonRequired] DamageVector Resonances);
public sealed record DefenseProvenance(int BuildNumber,string SourceSha256,string FitHash,string StaticRuleVersion);
public sealed record LayeredDefense([property: JsonRequired] string RuleVersion,[property: JsonRequired] List<DefenseLayer> Layers,
    DefenseProvenance? Provenance=null)
{
    public double TotalHitpoints=>AttributeEvaluator.Finite(Layers.Sum(l=>l.Hitpoints));
    public bool Destroyed=>Layers[2].Hitpoints==0;
}
public sealed record LayerDamageTrace(string Layer,double Before,double After,DamageVector Incoming,
    DamageVector ConsumedRaw,DamageVector Applied,DamageVector OverflowRaw);
public sealed record TypedDamageContribution(string SourceId,string CauseId,DamageVector Damage);
public sealed record LayeredDamageResult(string RuleVersion,LayeredDefense Defense,DamageVector Incoming,
    DamageVector OverkillRaw,List<LayerDamageTrace> Layers)
{
    public List<TypedDamageContribution> Contributions { get; init; } = [];
    public List<EffectContribution> DefenseEffects { get; init; } = [];
    public double AppliedHitpoints=>AttributeEvaluator.Finite(Layers.Sum(l=>l.Before-l.After));
}

/// <summary>Proportional packet consumption, no bleedthrough. Explicit experimental scheduling policy.</summary>
public static class LayeredDamage
{
    public const string RuleVersion="proportional-no-bleed-v1";
    public static void Validate(LayeredDefense defense)
    {
        if(defense.RuleVersion!=RuleVersion || defense.Layers is null || defense.Layers.Count!=3
            || !defense.Layers.Select(l=>l?.Name).SequenceEqual(new[]{"shield","armor","hull"}))
            throw new EngineException("DEFENSE_LAYERS","Explicit supported rule and ordered shield/armor/hull layers required.");
        foreach(var l in defense.Layers)
        {
            if(!double.IsFinite(l.Capacity)||l.Capacity<0||!double.IsFinite(l.Hitpoints)||l.Hitpoints<0||l.Hitpoints>l.Capacity||l.Resonances is null)
                throw new EngineException("DEFENSE_HP","Layer HP must be finite and in [0,capacity].");
            l.Resonances.Validate();
        }
        if(defense.Layers[2].Capacity<=0)throw new EngineException("DEFENSE_HP","Positive hull capacity required.");
        _=defense.TotalHitpoints;
    }
    public static LayeredDefense FromFit(EveFitAnalysis fit,string ruleVersion)
    {
        if(!fit.StaticCoverageComplete||fit.Errors.Count!=0||fit.Defense is null||fit.RuleVersion!=EveFitting.RuleVersion)
            throw new EngineException("DEFENSE_COVERAGE","Valid covered static defense required.");
        var result=new LayeredDefense(ruleVersion,fit.Defense.Layers.Select(l=>new DefenseLayer(l.Layer,l.Hitpoints,l.Hitpoints,
            new(l.Resonances["em"],l.Resonances["explosive"],l.Resonances["kinetic"],l.Resonances["thermal"]))).ToList(),
            new(fit.BuildNumber,fit.SourceSha256,fit.FitHash,fit.RuleVersion));
        Validate(result);return result;
    }
    public static LayeredDamageResult Apply(LayeredDefense input,DamageVector incoming)
    {
        Validate(input);incoming.Validate();
        var defense=Wire.Clone(input);var remaining=incoming;var trace=new List<LayerDamageTrace>();
        if(defense.Destroyed)return new(RuleVersion,defense,incoming,incoming,trace);
        for(var i=0;i<3;i++)
        {
            var layer=defense.Layers[i];var before=remaining;
            var projected=remaining.Multiply(layer.Resonances);projected.Validate();
            // An absent layer passes the entire raw packet. A present immune layer
            // consumes the whole packet without HP loss; it must not leak it inward.
            var fraction=layer.Hitpoints==0 ? 0 : projected.Total==0 ? 1 : Math.Min(1,layer.Hitpoints/projected.Total);
            var consumed=remaining.Scale(fraction);var applied=projected.Scale(fraction);
            var depleted=layer.Hitpoints>0&&projected.Total>=layer.Hitpoints;
            var after=depleted ? 0 : Math.Max(0,layer.Hitpoints-applied.Total);
            remaining=remaining.Scale(1-fraction);
            defense.Layers[i]=layer with{Hitpoints=after};
            trace.Add(new(layer.Name,layer.Hitpoints,after,before,consumed,applied,remaining));
        }
        return new(RuleVersion,defense,incoming,remaining,trace);
    }
}
