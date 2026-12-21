using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class DiagnosticAttributionTests(ITestOutputHelper output)
{
    private static string Root => Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
    private static CompiledFit Load(string id)
    {
        var c = CaseFiles.ReadCase(Path.Combine(Root, "cases/fits", id + ".json"));
        return FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
    }
    private static Outcome FindingAt(CompiledFit fit, int attribute)
        => new([new("attribute", "unchanged", new(fit.Items.Single(i => i.Path == "ship").Index, attribute))],
            [new("stat test", "unchanged")], 7, new() { ["source"] = (3, 4) });
    [Fact]
    public void SameAttributeSeparatesEffectsAndRetainsCountsExamplesAndUnattributedStats()
    {
        var clusters = new DiagnosticClusters();
        foreach (var (id, effect) in new[] { ("cargo-expander", 59), ("cargo-rig", 836) })
        {
            var fit = Load(id);
            var outcome = DiagnosticAttribution.Attribute(fit, FindingAt(fit, 38));
            Assert.Contains($"effect {effect} ({Shared.Data.Name(Shared.Data.Effect(effect))})",
                outcome.Mismatches[0].Cluster);
            Assert.EndsWith("unattributed/stat", outcome.Disputes[0].Cluster);
            clusters.Collect(outcome.Mismatches.Concat(outcome.Mismatches), "z-" + id);
            clusters.Collect(outcome.Mismatches, id);
        }
        Assert.Equal(2, clusters.Top(10).Count());
        Assert.All(clusters.Top(10), c => { Assert.Equal(2, c.Count); Assert.StartsWith("cargo-", c.Example); });
        Assert.Single(clusters.Top(1));
        Assert.EndsWith("base/unmodified", DiagnosticAttribution.Attribute(Load("cargo-rig"),
            FindingAt(Load("cargo-rig"), 283)).Mismatches[0].Cluster);
    }
    [Theory]
    [InlineData("sensor-kestrel-stacking", 211, "med:1", false)]
    [InlineData("act-rifter-ab", 37, "med:0", true)]
    public void UsesObservedStackingAndFormulaResults(string id, int attribute, string source, bool formula)
    {
        var fit = Load(id);
        var target = FindingAt(fit, attribute).Mismatches[0].Target!.Value;
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(fit.Program!);
        var applies = replay.Events
            .Where(e => e.Slot == fit.Slots[target] && e.Kind == AttributeReplayKind.Apply).ToArray();
        var winner = applies.OrderByDescending(e => Math.Abs(e.Result!.Value - e.Input!.Value)).First();
        var edge = fit.Edges.Single(e => e.Target == target && e.Id == winner.ModifierId);
        Assert.Equal(source, fit.Items[edge.SourceItem].Path);
        Assert.Equal(formula, edge.Formula is not null);
        if (!formula) { Assert.True(winner.Penalty < 1); Assert.Equal(applies[0].Operand, winner.Operand); }
        Assert.Same(edge, DiagnosticAttribution.Largest(fit, fit.Edges.Where(e => e.Target == target).ToArray(),
            [fit.Slots[target]], replay.Events)[fit.Slots[target]]);
        output.WriteLine($"{id}: {edge.Id}, input={winner.Input:R} operand={winner.Operand:R} " +
            $"penalty={winner.Penalty:R} result={winner.Result:R}");
    }
    [Fact]
    public void EqualObservedChangesTieByEffectThenSourceThenIdRegardlessOfEdgeOrder()
    {
        var fit = Load("cargo-rig");
        var target = FindingAt(fit, 38).Mismatches[0].Target!.Value;
        Edge[] edges = [new(target, ModifierOperation.ModAdd, default, [new(FormulaOp.Constant, 10)], 2, 836, 0),
            new(target, ModifierOperation.ModAdd, default, [new(FormulaOp.Constant, 10)], 3, 59, 1),
            new(target, ModifierOperation.ModAdd, default, [new(FormulaOp.Constant, 10)], 2, 59, 1),
            new(target, ModifierOperation.ModAdd, default, [new(FormulaOp.Constant, 10)], 2, 59, 0)];
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(100, true, true);
        foreach (var e in edges) builder.AddFormulaModifier(0, e.Id, e.Operation, false, 0,
            [new(FormulaOp.Constant, 10, 0, false)]);
        foreach (var order in new[] { edges, edges.Reverse().ToArray() })
        {
            var tied = new CompiledFit(Shared.Data, fit.Items, order, new() { [target] = 0 },
                builder.Build().Program, [], fit.Layout);
            Assert.Contains("effect 59 (", DiagnosticAttribution.Attribute(tied,
                FindingAt(tied, 38)).Mismatches[0].Cluster);
            Assert.Same(edges[3], DiagnosticAttribution.Largest(tied, order, [0],
                AttributeEvaluationReplay.ReplayInitialEvaluation(tied.Program!).Events)[0]);
        }
    }
    [Fact]
    public void ComparerTargetsAndVerdictsSurviveDiagnosticProjection()
    {
        var fit = Load("cargo-rig"); var result = fit.Evaluate();
        var comparer = new Comparer(Shared.Data, new(1e-9, []), []);
        var quirks = new Quirks(false, [], [], [], [], null, null, []);
        var reference = new Reference("source", new() { ["ship"] = new() { [38] = 1 } },
            new() { ["dps.total"] = 1 }, []);
        Assert.True(((Dictionary<string, double>)result.Stats).Remove("dps.total"));
        foreach (var refs in new List<(string, Reference, Quirks)>[]
            { [("source", reference, quirks)], [("source", reference, quirks),
                ("other", reference with { Items = new() { ["ship"] = new() { [38] = 2 } } }, quirks)] })
        {
            var outcome = comparer.Judge(fit, result, refs);
            var attributed = DiagnosticAttribution.Attribute(fit, outcome);
            Assert.Contains(attributed.Mismatches, f => f.Detail.Contains("missing statistic", StringComparison.Ordinal)
                && f.Cluster.EndsWith("unattributed/stat", StringComparison.Ordinal));
            Assert.Equal(outcome.Gaps, attributed.Gaps);
            Assert.Same(outcome.Agreement, attributed.Agreement);
            Assert.Equal(outcome.Mismatches.Select(f => (f.Detail, f.Target)),
                attributed.Mismatches.Select(f => (f.Detail, f.Target)));
            Assert.Equal(outcome.Disputes.Select(f => (f.Detail, f.Target)),
                attributed.Disputes.Select(f => (f.Detail, f.Target)));
            Assert.Contains(attributed.Mismatches.Concat(attributed.Disputes),
                f => f.Target?.Attribute == 38 && f.Cluster.Contains("effect 836 (", StringComparison.Ordinal));
        }
    }
}
