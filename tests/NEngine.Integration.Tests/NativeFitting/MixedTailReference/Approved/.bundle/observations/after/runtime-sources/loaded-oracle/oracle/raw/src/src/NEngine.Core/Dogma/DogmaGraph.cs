namespace NEngine.Core.Dogma;

public sealed record DogmaAttribute(int Id, string Name, int? UnitId, double? DefaultValue, bool Stackable)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? MinAttributeId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxAttributeId { get; init; }
}
public sealed record DogmaValue(double Value, string Origin);
public sealed record DogmaItem
{
    public required string Id { get; init; }
    public int TypeId { get; init; }
    public int GroupId { get; init; }
    public int CategoryId { get; init; }
    public required string OwnerId { get; init; }
    public required string ShipId { get; init; }
    public string? LocationId { get; init; }
    public string? OtherId { get; set; }
    public bool Online { get; init; } = true;
    public bool Overheated { get; init; }
    public Dictionary<int, int> RequiredSkills { get; init; } = [];
    public Dictionary<int, DogmaValue> Attributes { get; init; } = [];
}
public sealed record DogmaModifier(string Id, string SourceId, int SourceAttribute, string TargetId,
    int TargetAttribute, int Operation, bool PenaltyEligible, int EffectId, string PenaltyGroup = "default",
    DogmaFormula? Formula = null);
/// <summary>Explicit raw-Dogma arithmetic; physical unit bindings belong to the rule adapter.</summary>
public sealed record DogmaFormula
{
    public required string Operation { get; init; }
    public double? Constant { get; init; }
    public string? ItemId { get; init; }
    public int? AttributeId { get; init; }
    public bool RequirePositive { get; init; }
    public List<DogmaFormula> Arguments { get; init; } = [];
}
public sealed record DogmaGraph
{
    public Dictionary<int, DogmaAttribute> Definitions { get; init; } = [];
    public List<DogmaItem> Items { get; init; } = [];
    public List<DogmaModifier> Modifiers { get; init; } = [];
}
public sealed record DogmaStep(string ModifierId, int EffectId, string SourceId, int Operation, double SourceValue,
    double Penalty, double Before, double After)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DogmaFormula? Formula { get; init; }
}
public sealed record DogmaTrace(string Key, int AttributeId, string Name, int? UnitId, double BaseValue,
    string Origin, double Value, IReadOnlyList<string> Dependencies, IReadOnlyList<DogmaStep> Steps);

/// <summary>Raw Dogma value algebra. SDE units stay attached; physical conversion occurs at metric boundaries.</summary>
public sealed class DogmaEvaluator
{
    private readonly DogmaGraph graph;
    private readonly Dictionary<string, DogmaItem> items;
    private readonly Dictionary<(string Item,int Attribute),DogmaModifier[]> modifiersByTarget;
    private readonly ILookup<string,int> modifiedAttributes;
    private readonly Dictionary<string, DogmaTrace> cache = [];
    private readonly HashSet<string> visiting = [];
    public DogmaEvaluator(DogmaGraph input)
    {
        graph = input;
        if (graph.Items.Count > 2048 || graph.Modifiers.Count > 50000
            || graph.Items.Select(i => i.Id).Distinct().Count() != graph.Items.Count
            || graph.Modifiers.Select(m => m.Id).Distinct().Count() != graph.Modifiers.Count)
            throw new EngineException("DOGMA_GRAPH", "Graph identities must be unique and bounded.");
        if(graph.Definitions.Values.Any(d=>d is null||d.DefaultValue is double value&&!double.IsFinite(value)))
            throw new EngineException("DOGMA_GRAPH","Attribute defaults must be finite when declared.");
        foreach(var definition in graph.Definitions.Values)
            foreach(var bound in new[]{definition.MinAttributeId,definition.MaxAttributeId})
                if(bound is int id&&(id<=0||!graph.Definitions.ContainsKey(id)))
                    throw new EngineException("DOGMA_BOUND_REFERENCE","Attribute bounds must reference a defined positive attribute identity.");
        items = graph.Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        foreach (var item in items.Values)
            if (string.IsNullOrWhiteSpace(item.Id) || item.Id.Contains('/') || item.Attributes.Any(a => !graph.Definitions.ContainsKey(a.Key) || !double.IsFinite(a.Value.Value)))
                throw new EngineException("DOGMA_GRAPH", item.Id);
        foreach (var m in graph.Modifiers)
        {
            if (m.Operation is < -1 or > 7 || !items.ContainsKey(m.SourceId) || !items.ContainsKey(m.TargetId)
                || !graph.Definitions.ContainsKey(m.SourceAttribute) || !graph.Definitions.ContainsKey(m.TargetAttribute))
                throw new EngineException("DOGMA_MODIFIER", m.Id);
            if (m.Formula is not null) { var nodes = 0; ValidateFormula(m.Formula, 0, ref nodes); }
        }
        // Validate before taking an owned copy so invalid numbers/formula depth produce engine errors.
        graph = DogmaGraphCopy.Copy(input);
        items = graph.Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        modifiersByTarget=graph.Modifiers.GroupBy(m=>(m.TargetId,m.TargetAttribute)).ToDictionary(g=>g.Key,
            g=>g.OrderBy(m=>m.Operation).ThenBy(m=>m.Id,StringComparer.Ordinal).ToArray());
        modifiedAttributes=graph.Modifiers.ToLookup(m=>m.TargetId,m=>m.TargetAttribute,StringComparer.Ordinal);
    }
    public static double Penalty(int rank)
    {
        if (rank < 0) throw new EngineException("DOGMA_RANK", "Rank is zero-based and nonnegative.");
        return AttributeEvaluator.StackingPenalty(rank);
    }
    // Only used with the exact source-owned compiled snapshot which produced these traces.
    internal void SeedValidatedTraces(IEnumerable<DogmaTrace> traces){foreach(var trace in traces)cache.Add(trace.Key,trace);}
    public DogmaTrace Evaluate(string itemId, int attributeId)
    {
        var key = itemId + "/" + attributeId;
        if (cache.TryGetValue(key, out var cached)) return cached;
        if (!items.TryGetValue(itemId, out var item) || !graph.Definitions.TryGetValue(attributeId, out var definition))
            throw new EngineException("DOGMA_ATTRIBUTE", key);
        if (visiting.Count >= 128 || !visiting.Add(key)) throw new EngineException("DOGMA_CYCLE", key);
        try
        {
            var baseline = item.Attributes.GetValueOrDefault(attributeId);
            if (baseline is null)
            {
                if (definition.DefaultValue is null) throw new EngineException("DOGMA_DEFAULT_MISSING", key);
                baseline = new(definition.DefaultValue.Value, "declared_dogma_default");
            }
            var value = AttributeEvaluator.Finite(baseline.Value);
            var dependencies = new HashSet<string>(); var steps = new List<DogmaStep>();
            var mods = modifiersByTarget.GetValueOrDefault((itemId,attributeId))??[];
            var resolvedAll = mods.Select(m => {
                if (m.Formula is not null) return (Modifier: m, Source: EvaluateFormula(m.Formula, dependencies));
                dependencies.Add(m.SourceId + "/" + m.SourceAttribute);
                return (Modifier: m, Source: Evaluate(m.SourceId, m.SourceAttribute).Value); }).ToArray();
            var penalties = new Dictionary<string, double>();
            if (!definition.Stackable)
            {
                var ranked = resolvedAll.Where(x => x.Modifier.PenaltyEligible && x.Modifier.Operation is 0 or 1 or 4 or 5 or 6)
                    .Select(x => (x.Modifier, Factor: Factor(x.Modifier.Operation, x.Source))).Where(x => x.Factor != 1);
                foreach (var sign in ranked.GroupBy(x => (x.Modifier.PenaltyGroup, Negative: x.Factor < 1)))
                {
                    var rank = 0;
                    foreach (var x in sign.OrderByDescending(x => Math.Abs(x.Factor - 1)).ThenBy(x => x.Modifier.Id, StringComparer.Ordinal))
                        penalties[x.Modifier.Id] = Penalty(rank++);
                }
            }
            foreach (var phase in resolvedAll.GroupBy(m => m.Modifier.Operation))
            {
                // Repeating an identical assignment is unambiguous; retain every source in the trace.
                // Compare bits rather than a tolerance, including the sign of zero in serialized values.
                if (phase.Key is -1 or 7 && phase.Select(m=>BitConverter.DoubleToInt64Bits(m.Source)).Distinct().Skip(1).Any())
                    throw new EngineException("DOGMA_ASSIGNMENT_CONFLICT", key);
                foreach (var (m, source) in phase)
                {
                    var before = value; var penalty = penalties.GetValueOrDefault(m.Id, 1);
                    value = m.Operation switch {
                        -1 or 7 => source,
                        2 => value + source,
                        3 => value - source,
                        _ => value * (1 + (Factor(m.Operation, source) - 1) * penalty) };
                    value = AttributeEvaluator.Finite(value);
                    steps.Add(new(m.Id, m.EffectId, m.SourceId, m.Operation, source, penalty, before, value) { Formula = m.Formula });
                }
            }
            double? Limit(int? id){if(id is not int bound)return null;dependencies.Add(itemId+"/"+bound);return Evaluate(itemId,bound).Value;}
            var lower=Limit(definition.MinAttributeId);var upper=Limit(definition.MaxAttributeId);
            if(lower is double low&&upper is double high&&low>high)
                throw new EngineException("DOGMA_BOUND_RANGE","Resolved lower bound exceeds upper bound: "+key);
            void Bound(int? id,double? limit,string operation){
                if(id is not int bound||limit is not double number)return;
                var before=value;value=operation=="maximum"?Math.Max(value,number):Math.Min(value,number);
                var formula=new DogmaFormula{Operation=operation,Arguments=[new(){Operation="constant",Constant=before},new(){Operation="reference",ItemId=itemId,AttributeId=bound}]};
                // Derived assignment of the bounded result, not a fabricated SDE effect.
                steps.Add(new("attribute-bound:"+key+":"+operation,0,itemId,7,value,1,before,value){Formula=formula});
            }
            Bound(definition.MinAttributeId,lower,"maximum");Bound(definition.MaxAttributeId,upper,"minimum");
            return cache[key] = new(key, attributeId, definition.Name, definition.UnitId, baseline.Value, baseline.Origin,
                value, dependencies.Order(StringComparer.Ordinal).ToArray(), steps);
        }
        finally { visiting.Remove(key); }
    }
    private void ValidateFormula(DogmaFormula formula, int depth, ref int nodes)
    {
        if (depth > DogmaGraphCopy.MaximumFormulaDepth || ++nodes > DogmaGraphCopy.MaximumFormulaNodes || formula.Arguments is null)
            throw new EngineException("DOGMA_FORMULA", "Formula is too large or malformed.");
        var valid = formula.Operation switch {
            "constant" => formula.Constant is double number && double.IsFinite(number) && formula.ItemId is null && formula.AttributeId is null && formula.Arguments.Count == 0,
            "reference" => formula.Constant is null && formula.ItemId is not null && items.ContainsKey(formula.ItemId)
                && formula.AttributeId is int attribute && graph.Definitions.ContainsKey(attribute) && formula.Arguments.Count == 0,
            "add" or "multiply" or "divide" or "minimum" or "maximum" => formula.Constant is null && formula.ItemId is null && formula.AttributeId is null && formula.Arguments.Count == 2,
            _ => false };
        if (!valid) throw new EngineException("DOGMA_FORMULA", "Invalid formula fields or operation.");
        foreach (var child in formula.Arguments)
        {
            if (child is null) throw new EngineException("DOGMA_FORMULA", "Null formula argument.");
            ValidateFormula(child, depth + 1, ref nodes);
        }
    }
    private double EvaluateFormula(DogmaFormula formula, HashSet<string> dependencies)
        => DogmaFormulaMath.Evaluate(formula,(item,attribute)=>{
            dependencies.Add(item+"/"+attribute);return Evaluate(item,attribute).Value;
        });
    private static double Factor(int operation, double value) => operation switch {
        0 or 4 => value,
        1 or 5 => value == 0 ? throw new EngineException("DOGMA_DIVIDE_BY_ZERO", "Zero divisor.") : 1 / value,
        6 => 1 + value / 100,
        _ => throw new EngineException("DOGMA_OPERATION", operation.ToString()) };
    public Dictionary<string, DogmaTrace> EvaluateAll(bool includeUnusedSkills=true)
    {
        foreach (var item in graph.Items.Where(i=>includeUnusedSkills||i.CategoryId!=16).OrderBy(i => i.Id, StringComparer.Ordinal))
            foreach (var attr in item.Attributes.Keys.Concat(modifiedAttributes[item.Id]).Distinct().Order()) Evaluate(item.Id, attr);
        return Traces();
    }
    public Dictionary<string, DogmaTrace> Traces() => cache.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(p => p.Key, p => p.Value);
}

/// <summary>Shared arithmetic for validated Dogma formulas and engine-owned formula builders.</summary>
internal static class DogmaFormulaMath
{
    internal static double Evaluate(DogmaFormula formula,Func<string,int,double> read)
    {
        double value;
        if (formula.Operation == "constant") value = formula.Constant!.Value;
        else if (formula.Operation == "reference")
        {
            value = read(formula.ItemId!, formula.AttributeId!.Value);
        }
        else
        {
            var left = Evaluate(formula.Arguments[0], read);
            var right = Evaluate(formula.Arguments[1], read);
            value = formula.Operation switch {
                "add" => left + right, "multiply" => left * right,
                "minimum" => Math.Min(left,right), "maximum" => Math.Max(left,right),
                "divide" => right == 0 ? throw new EngineException("DOGMA_DIVIDE_BY_ZERO", "Formula denominator is zero.") : left / right,
                _ => throw new EngineException("DOGMA_FORMULA", formula.Operation) };
        }
        value = AttributeEvaluator.Finite(value);
        if (formula.RequirePositive && value <= 0) throw new EngineException("DOGMA_FORMULA_DOMAIN", "Formula requires a positive value.");
        return value;
    }
}

public static class DogmaScope
{
    public static IReadOnlyList<DogmaItem> Select(IReadOnlyList<DogmaItem> items, DogmaItem source, string domain,
        string function, int? groupId = null, int? skillId = null)
    {
        var context = domain switch { "itemID" => source.Id, "shipID" => source.ShipId, "charID" => source.OwnerId,
            "otherID" => source.OtherId, "structureID" => StructureContext(items,source), _ => throw new EngineException("DOGMA_DOMAIN", domain) };
        if (function is not ("ItemModifier" or "LocationModifier" or "LocationGroupModifier" or "LocationRequiredSkillModifier" or "OwnerRequiredSkillModifier"))
            throw new EngineException("DOGMA_FUNCTION", function);
        if (function == "LocationGroupModifier" && groupId is null || function is "LocationRequiredSkillModifier" or "OwnerRequiredSkillModifier" && skillId is null)
            throw new EngineException("DOGMA_SELECTOR", "Missing group or skill filter.");
        if (context is null) return [];
        if (!items.Any(i => i.Id == context)) throw new EngineException("DOGMA_CONTEXT", context);
        return items.Where(target => function switch {
            "ItemModifier" => target.Id == context,
            "LocationModifier" => target.LocationId == context,
            "LocationGroupModifier" => target.LocationId == context && target.GroupId == groupId,
            "LocationRequiredSkillModifier" => target.LocationId == context && target.RequiredSkills.ContainsKey(skillId!.Value),
            "OwnerRequiredSkillModifier" => target.OwnerId == context && target.RequiredSkills.ContainsKey(skillId!.Value), _ => false
        }).OrderBy(i => i.Id, StringComparer.Ordinal).ToArray();
    }
    private static string? StructureContext(IReadOnlyList<DogmaItem> items,DogmaItem source)
    {
        // A verified ship fitting has no controlled structure. This is a resolved
        // empty domain, not permission to ignore an unknown/relevant domain.
        var hull=items.SingleOrDefault(i=>i.Id==source.ShipId);
        if(hull?.CategoryId==6)return null;
        throw new EngineException("DOGMA_STRUCTURE_CONTEXT","Structure scope is not bound to an admitted ship-only context.");
    }
}
