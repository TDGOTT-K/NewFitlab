using System.Diagnostics;
using System.Text.Json;
using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;

// Usage: check [--case ID [--explain PATH:ATTR]] [--top N] [--disputes] [--json OUT]
// Prints case verdicts, reference agreement and the largest mismatch clusters. --case prints every finding.
var root = Arg("--root") ?? FindRoot();
var only = Arg("--case");
var top = int.TryParse(Arg("--top"), out var n) ? n : 10;
var clock = Stopwatch.StartNew();
var data = StaticData.LoadDefault(root);
var comparer = new Comparer(data, CaseFiles.ReadTolerance(root), SkillScaledCarriers(data));
string[] sources = ["pyfa", "legacy"];
var quirks = sources.ToDictionary(s => s, s => CaseFiles.ReadQuirks(root, s));
var verdicts = new Dictionary<string, int>(StringComparer.Ordinal);
var clusters = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
var disputeClusters = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
var agreement = sources.ToDictionary(s => s, _ => (Agree: 0, Total: 0));
var perCase = new SortedDictionary<string, string>(StringComparer.Ordinal);
int gaps = 0, disputes = 0, drifted = 0;

foreach (var file in Directory.GetFiles(Path.Combine(root, "cases", "fits"), "*.json").Order(StringComparer.Ordinal))
{
    var c = CaseFiles.ReadCase(file);
    if (only is not null && c.Id != only) continue;
    var refs = new List<(string, Reference, Quirks)>();
    foreach (var source in sources)
        if (CaseFiles.ReadReference(root, source, c.Id) is { } r)
        {
            // Pyfa's own data differs from our SDE beyond radius: its numbers for this case are not comparable.
            if (source == "pyfa" && r.DataMismatch.Any(m => m.Attribute != 162)) { drifted++; continue; }
            refs.Add((source, r, quirks[source]));
        }
    var parsed = Eft.Parse(data, c.Eft, SkillProfile.AllFive);
    string verdict;
    if (refs.Count == 0) verdict = "no-ref";
    else if (parsed.Fit is null || parsed.Errors.Count > 0) verdict = "input-error";
    else
    {
        var fit = FitCompiler.Compile(data, CaseFiles.WithStates(parsed.Fit, c.States, c.DroneActive));
        var result = fit.Evaluate();
        var outcome = comparer.Judge(fit, result, refs);
        verdict = outcome.Mismatches.Count == 0 ? "pass" : "fail";
        gaps += outcome.Gaps;
        disputes += outcome.Disputes.Count;
        foreach (var (source, (agree, total)) in outcome.Agreement)
            agreement[source] = (agreement[source].Agree + agree, agreement[source].Total + total);
        Collect(clusters, outcome.Mismatches, c.Id);
        Collect(disputeClusters, outcome.Disputes, c.Id);
        if (only is not null)
        {
            foreach (var f in outcome.Mismatches) Console.WriteLine("  MISMATCH " + f.Detail);
            foreach (var f in outcome.Disputes) Console.WriteLine("  disputed " + f.Detail);
            if (Arg("--explain") is { } what) Explain(fit, result, what);
        }
    }
    if (only is not null && parsed.Errors.Count > 0) Console.WriteLine("  input: " + string.Join("; ", parsed.Errors));
    verdicts[verdict] = verdicts.GetValueOrDefault(verdict) + 1;
    perCase[c.Id] = verdict;
}

Console.WriteLine(string.Join("  ", new[] { "pass", "fail", "input-error", "no-ref" }
        .Select(v => $"{v} {verdicts.GetValueOrDefault(v)}"))
    + $"   (values: {disputes} disputed, {gaps} reference gaps; " +
    $"{drifted} pyfa refs dropped for data drift)");
Console.WriteLine("agreement with engine: " + string.Join("  ", agreement.Select(a =>
    $"{a.Key} {a.Value.Agree}/{a.Value.Total}")));
var shown = Arg("--disputes") is not null || args.Contains("--disputes") ? disputeClusters : clusters;
foreach (var (key, cases) in shown.OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Key).Take(top))
    Console.WriteLine($"  {cases.Count,4} cases  {key}  (e.g. {cases.Min})");
Console.WriteLine($"{perCase.Count} cases in {clock.Elapsed.TotalSeconds:F1} s");
if (Arg("--json") is { } jsonOut)
    File.WriteAllText(jsonOut, JsonSerializer.Serialize(new { verdicts, cases = perCase }));
return verdicts.GetValueOrDefault("fail") > 0 || verdicts.GetValueOrDefault("input-error") > 0 ? 1 : 0;

static void Collect(Dictionary<string, SortedSet<string>> into, List<Finding> findings, string id)
{
    foreach (var f in findings)
    {
        if (!into.TryGetValue(f.Cluster, out var set)) into[f.Cluster] = set = new(StringComparer.Ordinal);
        set.Add(id);
    }
}

// Hull attributes that skills pre-multiply by skillLevel (e.g. shipBonusMF). In SDE dogma the multiplied value
// lives on the hull; Pyfa keeps the raw value and multiplies where it is used. Uses are still compared.
static HashSet<int> SkillScaledCarriers(StaticData data)
{
    var result = new HashSet<int>();
    foreach (var effect in data.Effects)
        foreach (var m in data.Modifiers(effect))
            if (m.Operation == 0 && m.ModifyingAttributeId == 280 && m.Func == ModifierFunc.ItemModifier
                && m.Domain == ModifierDomain.Ship)
                result.Add(m.ModifiedAttributeId);
    return result;
}

void Explain(CompiledFit fit, FitResult result, string what)
{
    var colon = what.LastIndexOf(':');
    var path = what[..colon];
    var attribute = int.Parse(what[(colon + 1)..], System.Globalization.CultureInfo.InvariantCulture);
    var item = fit.Items.Single(i => i.Path == path);
    Console.WriteLine($"explain {path} {attribute} = {result.Items[path].GetValueOrDefault(attribute)}");
    var target = new ItemAttribute(item.Index, attribute);
    foreach (var e in fit.Edges.Where(e => e.Target == target).OrderBy(e => e.Operation))
    {
        var src = fit.Items[e.SourceItem];
        var name = src.TypeId >= 0 ? data.Name(data.Type(src.TypeId)) : "?";
        Console.WriteLine($"  {e.Operation,-12} from {src.Kind} {name} effect {e.EffectId} " +
            $"({data.Name(data.Effect(e.EffectId))}) attr {e.Source.Attribute}");
    }
}

string? Arg(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static string FindRoot()
{
    var dir = new DirectoryInfo(Environment.CurrentDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "NEngine.slnx"))) dir = dir.Parent;
    return dir?.FullName ?? throw new InvalidOperationException("Run inside the repository.");
}
