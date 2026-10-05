namespace NEngine.Core;

public sealed record DiagnosticContext(string? FieldPath=null,int? TypeId=null,string? InstanceId=null,string? ResourceId=null,
    double? Used=null,double? Limit=null,int? SkillTypeId=null,IReadOnlyList<string>? Dependencies=null);
public sealed class EngineException(string code, string message,DiagnosticContext? details=null) : Exception(message)
{
    public string Code { get; } = code;
    public DiagnosticContext? Details { get; } = details;
    public IReadOnlyList<Fitting.FitIssue>? Issues { get; init; }
}

public record Quantity(double Value, string Unit);
public record Expression
{
    public string Op { get; init; } = "constant";
    public double? Value { get; init; }
    public string Unit { get; init; } = "scalar";
    public string? Ref { get; init; }
    public List<Expression> Args { get; init; } = [];
}
public record AttributeDefinition(string Unit, Expression Base);
public record AttributeObject
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
    public string? OwnerId { get; init; }
    public List<string> Tags { get; init; } = [];
    public Dictionary<string, AttributeDefinition> Attributes { get; init; } = [];
}
public record TargetSelector
{
    public List<string> Ids { get; init; } = [];
    public string? Kind { get; init; }
    public string? OwnerId { get; init; }
    public List<string> Tags { get; init; } = [];
    public bool Matches(AttributeObject obj) => (Ids.Count == 0 || Ids.Contains(obj.Id))
        && (Kind is null || Kind == obj.Kind) && (OwnerId is null || OwnerId == obj.OwnerId)
        && Tags.All(obj.Tags.Contains);
}
public record AttributeModifier
{
    public required string Id { get; init; }
    public required string SourceId { get; init; }
    public required TargetSelector Target { get; init; }
    public required string Attribute { get; init; }
    public required string Operation { get; init; }
    public required Expression Value { get; init; }
    public bool Enabled { get; init; } = true;
    public string? StackingGroup { get; init; }
}
public record AttributeDocument
{
    public int SchemaVersion { get; init; } = 1;
    public required string Id { get; init; }
    public string Verification { get; init; } = "synthetic";
    public List<AttributeObject> Objects { get; init; } = [];
    public List<AttributeModifier> Modifiers { get; init; } = [];
}
public record ModifierTrace(string RuleId, string SourceId, string Operation,
    double SourceValue, double Penalty, double Before, double After);
public record AttributeTrace(string Key, Quantity Base, Quantity Final,
    IReadOnlyList<string> Dependencies, IReadOnlyList<ModifierTrace> Steps);

/// <summary>Pure, per-evaluation graph. No global mutable caches or silent default values.</summary>
public sealed class AttributeEvaluator
{
    public static double StackingPenalty(int rank)
    {
        if (rank < 0) throw new EngineException("STACKING_RANK", "Rank must be nonnegative.");
        return Math.Exp(-Math.Pow(rank, 2) / 7.1289);
    }
    private readonly AttributeDocument document;
    private readonly Dictionary<string, AttributeObject> objects;
    private readonly Dictionary<string, AttributeTrace> cache = [];
    private readonly HashSet<string> visiting = [];
    private static readonly HashSet<string> Units = ["scalar", "hp", "s", "m", "mm", "gj", "hp/s", "gj/s", "m/s", "kg", "cpu", "pg"];

    public AttributeEvaluator(AttributeDocument document)
    {
        this.document = document;
        if (document.SchemaVersion != 1) Fail("SCHEMA_VERSION", "Unsupported attribute schema.");
        if (document.Objects.Count > 1000 || document.Modifiers.Count > 10000) Fail("LIMIT", "Attribute document too large.");
        if (document.Objects.Select(o => o.Id).Distinct().Count() != document.Objects.Count
            || document.Modifiers.Select(m => m.Id).Distinct().Count() != document.Modifiers.Count)
            Fail("DUPLICATE_ID", "Object and modifier identities must be unique.");
        objects = document.Objects.ToDictionary(o => o.Id, StringComparer.Ordinal);
        foreach (var obj in document.Objects)
        {
            if (string.IsNullOrWhiteSpace(obj.Id) || obj.Id.Contains('/')) Fail("INVALID_ID", "Object ID must be nonempty without '/'.");
            foreach (var (name, def) in obj.Attributes)
            {
                if (string.IsNullOrWhiteSpace(name) || name.Contains('/')) Fail("INVALID_ID", "Invalid attribute name.");
                if (!Units.Contains(def.Unit)) Fail("UNIT_UNKNOWN", def.Unit);
            }
        }
        foreach (var m in document.Modifiers)
        {
            if (!objects.ContainsKey(m.SourceId)) Fail("UNKNOWN_SOURCE", m.SourceId);
            if (m.Operation is not ("add" or "multiply" or "percent")) Fail("RULE_UNSUPPORTED", m.Operation);
            if (m.Operation == "add" && m.StackingGroup is not null) Fail("RULE_UNSUPPORTED", "Additive effects cannot use multiplicative penalties.");
            foreach (var id in m.Target.Ids) if (!objects.ContainsKey(id)) Fail("UNKNOWN_TARGET", id);
        }
    }

    public Dictionary<string, AttributeTrace> EvaluateAll()
    {
        foreach (var obj in objects.Values.OrderBy(o => o.Id, StringComparer.Ordinal))
            foreach (var attr in obj.Attributes.Keys.Order(StringComparer.Ordinal)) Evaluate($"{obj.Id}/{attr}");
        return cache.OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Value);
    }

    public AttributeTrace Evaluate(string key)
    {
        if (cache.TryGetValue(key, out var found)) return found;
        var parts = key.Split('/');
        if (parts.Length != 2 || !objects.TryGetValue(parts[0], out var obj)
            || !obj.Attributes.TryGetValue(parts[1], out var def))
            throw new EngineException("UNKNOWN_ATTRIBUTE", key);
        if (!visiting.Add(key)) throw new EngineException("DEPENDENCY_CYCLE", string.Join(" -> ", visiting.Append(key)));
        try
        {
            var dependencies = new HashSet<string>(StringComparer.Ordinal);
            var baseline = Eval(def.Base, dependencies, 0);
            SameUnit(def.Unit, baseline.Unit);
            var value = baseline.Value;
            var steps = new List<ModifierTrace>();
            var mods = document.Modifiers.Where(m => m.Enabled && m.Attribute == parts[1] && m.Target.Matches(obj))
                .OrderBy(m => m.Id, StringComparer.Ordinal).ToArray();
            foreach (var m in mods.Where(m => m.Operation == "add"))
            {
                var q = Eval(m.Value, dependencies, 0); SameUnit(def.Unit, q.Unit);
                var before = value; value = Finite(value + q.Value);
                steps.Add(new(m.Id, m.SourceId, m.Operation, q.Value, 1, before, value));
            }
            var multipliers = mods.Where(m => m.Operation != "add").Select(m =>
            {
                var q = Eval(m.Value, dependencies, 0); SameUnit("scalar", q.Unit);
                var factor = m.Operation == "percent" ? 1 + q.Value / 100 : q.Value;
                if (factor < 0) Fail("INVALID_MULTIPLIER", m.Id);
                return (Rule: m, Source: q.Value, Factor: factor);
            }).ToArray();
            var ranks = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var group in multipliers.Where(m => m.Rule.StackingGroup is not null)
                .GroupBy(m => (m.Rule.StackingGroup, Negative: m.Factor < 1)))
            {
                var rank = 0;
                foreach (var m in group.OrderByDescending(m => Math.Abs(m.Factor - 1)).ThenBy(m => m.Rule.Id, StringComparer.Ordinal))
                    ranks[m.Rule.Id] = StackingPenalty(rank++);
            }
            foreach (var m in multipliers)
            {
                var penalty = ranks.GetValueOrDefault(m.Rule.Id, 1);
                var before = value; value = Finite(value * (1 + (m.Factor - 1) * penalty));
                steps.Add(new(m.Rule.Id, m.Rule.SourceId, m.Rule.Operation, m.Source, penalty, before, value));
            }
            return cache[key] = new(key, baseline, new(value, def.Unit), dependencies.Order(StringComparer.Ordinal).ToArray(), steps);
        }
        finally { visiting.Remove(key); }
    }

    private Quantity Eval(Expression expr, HashSet<string> dependencies, int depth)
    {
        if (depth > 64) throw new EngineException("EXPRESSION_DEPTH", "Expression nesting exceeds 64.");
        if (expr.Op == "constant")
        {
            if (expr.Value is null || !Units.Contains(expr.Unit)) throw new EngineException("INVALID_CONSTANT", "Constant requires a finite value and known unit.");
            return new(Finite(expr.Value.Value), expr.Unit);
        }
        if (expr.Op == "ref")
        {
            var key = expr.Ref ?? throw new EngineException("UNKNOWN_ATTRIBUTE", "Reference is required.");
            dependencies.Add(key); return Evaluate(key).Final;
        }
        if (expr.Op is not ("sum" or "multiply" or "divide")) throw new EngineException("RULE_UNSUPPORTED", expr.Op);
        if (expr.Args.Count != 2) throw new EngineException("ARITY", "Binary expression requires two arguments.");
        var a = Eval(expr.Args[0], dependencies, depth + 1); var b = Eval(expr.Args[1], dependencies, depth + 1);
        if (expr.Op == "sum") { SameUnit(a.Unit, b.Unit); return new(Finite(a.Value + b.Value), a.Unit); }
        if (expr.Op == "multiply")
        {
            if (a.Unit != "scalar" && b.Unit != "scalar") throw new EngineException("UNIT_MISMATCH", "Multiplication currently requires one scalar operand.");
            return new(Finite(a.Value * b.Value), a.Unit == "scalar" ? b.Unit : a.Unit);
        }
        if (b.Value == 0) throw new EngineException("DIVIDE_BY_ZERO", "Zero denominator.");
        var unit = a.Unit == b.Unit ? "scalar" : b.Unit == "scalar" ? a.Unit
            : b.Unit == "s" && a.Unit is "hp" or "gj" or "m" ? a.Unit + "/s"
            : throw new EngineException("UNIT_MISMATCH", $"Unsupported quotient {a.Unit}/{b.Unit}.");
        return new(Finite(a.Value / b.Value), unit);
    }
    public static double Finite(double value) => double.IsFinite(value) ? value : throw new EngineException("NON_FINITE", "Non-finite number.");
    private static void SameUnit(string a, string b) { if (a != b) Fail("UNIT_MISMATCH", $"Expected {a}, received {b}."); }
    private static void Fail(string code, string message) => throw new EngineException(code, message);
}
