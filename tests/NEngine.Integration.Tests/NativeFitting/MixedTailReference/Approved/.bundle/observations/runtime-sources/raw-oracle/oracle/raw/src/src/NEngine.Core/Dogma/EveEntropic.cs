using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveEntropicProjection(double StepPercent,double MaximumBonusPercent,double ColdDps,double MaximumDps,
    long RampSteps,double RampTimeSeconds,IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>EveEntropic.RuleVersion;
    public string Scope=>"cold_and_maximum_nominal_damage_uninterrupted_same_target_before_application";
}

public static class EveEntropic
{
    public const string RuleVersion="native-entropic-input-v1";
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault)
    {
        if(module.CategoryId!=7||module.GroupId!=1986||!isDefault||effect.GetProperty("effectCategoryID").GetInt32()!=2
            ||effect.GetProperty("dischargeAttributeID").GetInt32()!=6||effect.GetProperty("durationAttributeID").GetInt32()!=51
            ||effect.GetProperty("rangeAttributeID").GetInt32()!=54||effect.GetProperty("trackingSpeedAttributeID").GetInt32()!=160
            ||effect.TryGetProperty("falloffAttributeID",out _)||effect.TryGetProperty("modifierInfo",out var modifiers)&&modifiers.GetArrayLength()!=0)
            throw new EngineException("ENTROPIC_METADATA","Expected native disintegrator activation metadata.");
        foreach(var id in new[]{2733,2734})if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=127||!module.Attributes.TryGetValue(id,out var value)||!double.IsFinite(value.Value)||value.Value<=0)
            throw new EngineException("ENTROPIC_ATTRIBUTE","Explicit positive absolute-percent ramp attributes required.");
        var hull=graph.Items.Single(i=>i.Id=="ship");var restrictions=module.Attributes.Where(a=>graph.Definitions[a.Key].Name.StartsWith("canFitShipType",StringComparison.Ordinal)).ToArray();
        if(restrictions.Length==0||restrictions.Any(a=>graph.Definitions[a.Key].UnitId!=116||a.Value.Value<=0||a.Value.Value>int.MaxValue||a.Value.Value!=Math.Truncate(a.Value.Value))
            ||!restrictions.Any(a=>a.Value.Value==hull.TypeId))throw new EngineException("ENTROPIC_HULL","Hull must match an explicit official disintegrator fitting restriction.");
        // Effect 6995 has a hard optimal-range boundary and no falloff parameter. The generic
        // SDE attribute default is 1 meter; it is not a physical tail for this weapon mechanism.
        if(!module.Attributes.ContainsKey(158))module.Attributes.Add(158,new(0,"native_entropic_hard_optimal_range"));
    }
    public static SpoolSettings Settings(DogmaEvaluator evaluator,string module)
    {
        double Read(int id){var t=evaluator.Evaluate(module,id);if(t.UnitId!=127||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value)||t.Value<=0)throw new EngineException("ENTROPIC_ATTRIBUTE","Sourced fitted ramp parameters required.");return t.Value*100;}
        var settings=new SpoolSettings(Read(2733),Read(2734));
        if(settings.StepPercent>1000||settings.MaximumBonusPercent>1000||settings.MaximumBonusPercent/settings.StepPercent>100000)
            throw new EngineException("ENTROPIC_ATTRIBUTE","Ramp parameters exceed the simulation bounds.");
        var falloff=evaluator.Evaluate(module,158);if(falloff.UnitId!=1||falloff.Value!=0)throw new EngineException("ENTROPIC_FALLOFF","Native disintegrators require zero falloff; do not invent a range tail.");
        return settings;
    }
    public static EveEntropicProjection Project(DogmaEvaluator evaluator,string module,double damage,double cycle)
    {
        var s=Settings(evaluator,module);var steps=checked((long)Math.Ceiling(s.MaximumBonusPercent/s.StepPercent));
        return new(s.StepPercent,s.MaximumBonusPercent,damage/cycle,damage*(1+s.MaximumBonusPercent/100)/cycle,steps,steps*cycle,[module+"/2733",module+"/2734",module+"/158"]);
    }
}
