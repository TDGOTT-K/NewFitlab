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
if (args.Contains("--replay-corpus"))
    return await ReplayCorpus.Run(data, root, Arg("--replay-output") ?? Path.Combine(root, "artifacts/replay-corpus"));
ReplayCorpus.ValidateAccounting(root);
var comparer = new Comparer(data, CaseFiles.ReadTolerance(root), SkillScaledCarriers(data));
string[] sources = ["pyfa", "legacy"];
var quirks = sources.ToDictionary(s => s, s => CaseFiles.ReadQuirks(root, s));
var verdicts = new Dictionary<string, int>(StringComparer.Ordinal);
var clusters = new DiagnosticClusters();
var disputeClusters = new DiagnosticClusters();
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
    var parsed = Eft.Parse(data, c.Eft, c.Skills);
    string verdict;
    if (refs.Count == 0) verdict = "no-ref";
    else if (parsed.Fit is null || parsed.Errors.Count > 0) verdict = "input-error";
    else
    {
        var fit = FitCompiler.Compile(data, CaseFiles.WithStates(parsed.Fit, c.States, c.DroneActive));
        var result = fit.Evaluate();
        var outcome = DiagnosticAttribution.Attribute(fit, comparer.Judge(fit, result, refs));
        verdict = outcome.Mismatches.Count == 0 ? "pass" : "fail";
        gaps += outcome.Gaps;
        disputes += outcome.Disputes.Count;
        foreach (var (source, (agree, total)) in outcome.Agreement)
            agreement[source] = (agreement[source].Agree + agree, agreement[source].Total + total);
        clusters.Collect(outcome.Mismatches, c.Id);
        disputeClusters.Collect(outcome.Disputes, c.Id);
        if (only is not null)
        {
            foreach (var f in outcome.Adjudications) Console.WriteLine("  adjudicated " + f.Detail);
            foreach (var f in outcome.Mismatches) Console.WriteLine("  MISMATCH " + f.Detail);
            foreach (var f in outcome.Disputes) Console.WriteLine("  disputed " + f.Detail);
            if (Arg("--explain") is { } what) ExplainTrace.Write(fit, result, what, Console.Out);
        }
    }
    if (only is not null && parsed.Errors.Count > 0) Console.WriteLine("  input: " + string.Join("; ", parsed.Errors));
    verdicts[verdict] = verdicts.GetValueOrDefault(verdict) + 1;
    perCase[c.Id] = verdict;
}

var staticVerdicts = new Dictionary<string, int>(verdicts, StringComparer.Ordinal);
var combatGroups = new SortedDictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
foreach (var c in CombatCases.Run(root, only, comparer).Concat(WarpCases.Run(root, only, comparer)))
{
    if (!combatGroups.TryGetValue(c.Group, out var group)) combatGroups[c.Group] = group = new();
    group[c.Verdict] = group.GetValueOrDefault(c.Verdict) + 1;
    verdicts[c.Verdict] = verdicts.GetValueOrDefault(c.Verdict) + 1;
    perCase[c.Id] = c.Verdict;
    if (c.Outcome is not { } outcome) continue;
    disputes += outcome.Disputes.Count;
    clusters.Collect(outcome.Mismatches, c.Id);
    disputeClusters.Collect(outcome.Disputes, c.Id);
    foreach (var (source, (agree, total)) in outcome.Agreement)
    {
        var previous = agreement.GetValueOrDefault(source);
        agreement[source] = (previous.Agree + agree, previous.Total + total);
    }
    if (only is not null)
        foreach (var finding in outcome.Mismatches) Console.WriteLine("  MISMATCH " + finding.Detail);
}

// Preserve legacy static/combat accounting; derived rows are only credited after their comparisons execute.
var derivedGroups = DerivedCases.Groups.ToDictionary(name => name, _ => new DerivedGroup(), StringComparer.Ordinal);
foreach (var derived in DerivedCases.Run(root, only, data))
{
    derivedGroups[derived.Group].Add(derived);
    verdicts[derived.Verdict] = verdicts.GetValueOrDefault(derived.Verdict) + 1;
    perCase[derived.Id] = derived.Verdict;
    gaps += derived.ReferenceGaps;
    if (only is not null || derived.Verdict == "fail")
        foreach (var failure in derived.Failures.Take(only is null ? top : int.MaxValue))
            Console.WriteLine($"  derived MISMATCH {derived.Id}: {failure}");
}

Console.WriteLine(string.Join("  ", new[] { "pass", "fail", "input-error", "no-ref" }
        .Select(v => $"{v} {verdicts.GetValueOrDefault(v)}"))
    + $"   (values: {disputes} disputed, {gaps} reference gaps; " +
    $"{drifted} pyfa refs dropped for data drift)");
Console.WriteLine($"static: pass {staticVerdicts.GetValueOrDefault("pass")} "
    + $"fail {staticVerdicts.GetValueOrDefault("fail")}");
foreach (var (name, group) in combatGroups)
    Console.WriteLine($"combat {name}: pass {group.GetValueOrDefault("pass")} "
        + $"fail {group.GetValueOrDefault("fail")} no-ref {group.GetValueOrDefault("no-ref")}");
foreach (var (name, group) in derivedGroups)
    Console.WriteLine($"derived {name}: pass {group.Pass} fail {group.Fail} no-ref {group.NoRef} "
        + $"comparisons {group.Comparisons} reference-gaps {group.ReferenceGaps}");
Console.WriteLine("agreement with engine: " + string.Join("  ", agreement.Select(a =>
    $"{a.Key} {a.Value.Agree}/{a.Value.Total}")));
var shown = Arg("--disputes") is not null || args.Contains("--disputes") ? disputeClusters : clusters;
foreach (var (key, count, example) in shown.Top(top))
    Console.WriteLine($"  {count,4} cases  {key}  (e.g. {example})");
Console.WriteLine($"{perCase.Count} cases in {clock.Elapsed.TotalSeconds:F1} s");
if (Arg("--json") is { } jsonOut)
    File.WriteAllText(jsonOut,
        JsonSerializer.Serialize(new { verdicts, cases = perCase, staticVerdicts, combatGroups,
            derivedGroups = derivedGroups.ToDictionary(g => g.Key, g => new
            {
                pass = g.Value.Pass, fail = g.Value.Fail, noRef = g.Value.NoRef,
                comparisons = g.Value.Comparisons, referenceGaps = g.Value.ReferenceGaps
            }) }));
return verdicts.GetValueOrDefault("fail") > 0 || verdicts.GetValueOrDefault("input-error") > 0 ? 1 : 0;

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
