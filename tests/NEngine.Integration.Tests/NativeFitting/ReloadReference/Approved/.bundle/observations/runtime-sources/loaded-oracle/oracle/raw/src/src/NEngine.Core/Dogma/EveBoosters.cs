using System.Text.Json;

namespace NEngine.Core.Dogma;

/// <summary>A static planning selection, not a claim that a consumption roll succeeded.</summary>
public sealed record EveFitBooster
{
    public required string Id { get; init; }
    public int TypeId { get; init; }
    public List<int> EnabledSideEffects { get; init; } = [];
}
public sealed record EveBoosterSideEffect(int EffectId,int ChanceAttributeId,double Probability,bool Enabled);
public sealed record EveBoosterProjection(string InstanceId,int TypeId,int Slot,double DurationSeconds,List<EveBoosterSideEffect> SideEffects)
{
    public double ProbabilityOfAnySideEffect=>1-SideEffects.Aggregate(1.0,(p,e)=>p*(1-e.Probability));
    public double ExpectedSideEffectCount=>SideEffects.Sum(e=>e.Probability);
}

public static class EveBoosters
{
    // Shared by fitting, pilot plans, receipt sampling and study provenance.
    // An omitted selection defaults to []; explicit null is malformed, not "no side effects".
    public static void ValidateInput(IReadOnlyList<EveFitBooster>? boosters)
    {
        if(boosters is null||boosters.Count>32)
            throw new EngineException("EVE_FIT_INPUT","Use a non-null booster roster with at most 32 entries.",new(FieldPath:"/boosters"));
        for(var i=0;i<boosters.Count;i++){
            var booster=boosters[i];
            if(booster is null)throw new EngineException("EVE_FIT_INPUT","Booster entries must not be null.",new(FieldPath:"/boosters/"+i));
            var selected=booster.EnabledSideEffects;
            if(selected is null||selected.Count>32||selected.Distinct().Count()!=selected.Count)
                throw SelectionError(booster,i);
        }
    }
    public static void ValidateSelection(EveFitBooster booster,int index,IReadOnlyDictionary<int,int> chances)
    {
        if(booster.EnabledSideEffects.Any(e=>!chances.ContainsKey(e)))throw SelectionError(booster,index);
    }
    static EngineException SelectionError(EveFitBooster booster,int index)=>new("EVE_BOOSTER_SELECTION",
        "Use a non-null list of at most 32 unique side effect IDs belonging to this booster.",
        new(FieldPath:"/boosters/"+index+"/enabledSideEffects",TypeId:booster.TypeId,InstanceId:booster.Id));

    public static int Slot(DogmaGraph graph,DogmaItem item)
    {
        if(item.CategoryId!=20||item.GroupId!=303||!item.Attributes.TryGetValue(1087,out var slot)||!double.IsFinite(slot.Value)
            ||slot.Value is <1 or >32||slot.Value!=Math.Truncate(slot.Value)
            ||!graph.Definitions.TryGetValue(1087,out var definition)||definition.UnitId!=136
            ||!item.Attributes.TryGetValue(330,out var duration)||!double.IsFinite(duration.Value)||duration.Value<=0
            ||item.Attributes.TryGetValue(331,out var implant)&&implant.Value!=0)
            throw new EngineException("EVE_BOOSTER_CATEGORY","A conventional booster with explicit official slot and duration is required.");
        return checked((int)slot.Value);
    }
    public static int? ChanceAttribute(JsonElement effect)
    {
        if(!effect.TryGetProperty("fittingUsageChanceAttributeID",out var chance))return null;
        if(chance.ValueKind!=JsonValueKind.Number||!chance.TryGetInt32(out var id)||id is <1089 or >1093)
            throw new EngineException("EVE_BOOSTER_CHANCE","Unverified side effect chance attribute.");
        return id;
    }
    public static EveBoosterProjection Project(DogmaEvaluator evaluator,DogmaItem node,EveFitBooster input,int slot,Dictionary<int,int> chances)
    {
        var duration=evaluator.Evaluate(node.Id,330);
        if(duration.UnitId!=101||duration.Value<=0||!double.IsFinite(duration.Value))throw new EngineException("EVE_BOOSTER_DURATION",node.Id);
        var effects=new List<EveBoosterSideEffect>();
        foreach(var (effect,attribute) in chances.OrderBy(p=>p.Key)){
            if(!node.Attributes.ContainsKey(attribute))throw new EngineException("EVE_BOOSTER_CHANCE","Explicit probability required.");
            var chance=evaluator.Evaluate(node.Id,attribute);
            if(chance.UnitId!=127||!double.IsFinite(chance.Value)||chance.Value is <0 or >1)throw new EngineException("EVE_BOOSTER_CHANCE",node.Id);
            effects.Add(new(effect,attribute,chance.Value,input.EnabledSideEffects.Contains(effect)));
        }
        return new(input.Id,input.TypeId,slot,duration.Value/1000,effects);
    }
}
