using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class PanicSelfReceptionTests
{
    [Theory]
    [InlineData(0, false), InlineData(5, false), InlineData(0, true), InlineData(5, true)]
    public void AcceptedContributionsPreserveIndependentChannelsAndSettleBack(int level, bool hardener)
    {
        // Rule regressions under auto-decision #675, not invented Pyfa/legacy active captures.
        var input = Eft.Parse(Shared.Data, "[Rorqual, PANIC]\nPulse Activated Nexus Invulnerability Core\n"
            + "\nEM Shield Hardener II\nHeavy Capacitor Booster II, Cap Booster 800\n\nDamage Control II\n",
            new SkillProfile(new Dictionary<int, int> { [44067] = level }, 5)).Fit!;
        input = input with { Modules = input.Modules.Select(m => m.Rack == Rack.Med && m.Index == 0 && hardener
            ? m with { State = ModuleState.Active } : m).ToArray() };
        FitInput State(ModuleState state) => input with { Modules = input.Modules.Select(m =>
            m.TypeId == 42522 ? m with { State = state } : m).ToArray() };
        var online = FitCompiler.Compile(Shared.Data, input); var baseline = online.Evaluate();
        var runtime = FitCompiler.Compile(Shared.Data, input, null, runtimeStates: true);
        var attributes = new AttributeState(runtime.Program!); runtime.InitializeGuards(attributes);
        var source = runtime.Items.Single(i => i.TypeId == 42522);
        var coverage = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6719);
        Assert.Equal(NEngine.Data.Export.EffectCoverageStatus.Unimplemented, coverage.Status);
        Assert.Contains("active reference gap and inactive controls remain", coverage.Reason);
        foreach (var state in new[] { ModuleState.Offline, ModuleState.Online, ModuleState.Active,
                     ModuleState.Online, ModuleState.Offline })
        {
            var fit = FitCompiler.Compile(Shared.Data, State(state)); var result = fit.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            attributes.SetGuard(source.Index * 3, state >= ModuleState.Online);
            attributes.SetGuard(source.Index * 3 + 1, state >= ModuleState.Active); attributes.Settle();
            var edges = fit.Edges.Where(e => e.EffectId == 6719).ToArray();
            Assert.Equal(state == ModuleState.Active ? 8 : 0, edges.Length);
            foreach (var (attribute, factor) in new[] { (271, 0.0001), (272, 0.0001), (273, 0.0001),
                         (274, 0.0001), (479, 0.1), (4, 2.0), (37, 0.5), (564, 0.25) })
            {
                var expected = baseline.Attribute("ship", attribute) * (state == ModuleState.Active ? factor : 1);
                Assert.Equal(expected, result.Attribute("ship", attribute), tolerance: expected * 1e-12);
                Assert.Equal(BitConverter.DoubleToInt64Bits(result.Attribute("ship", attribute)),
                    BitConverter.DoubleToInt64Bits(attributes.Get(runtime.Slots[new(FitItems.Hull, attribute)])));
                if (state != ModuleState.Active) continue;
                var edge = Assert.Single(edges, e => e.Target == new ItemAttribute(FitItems.Hull, attribute));
                Assert.Equal((source.Index, ModifierOperation.PostMultiply), (edge.SourceItem, edge.Operation));
                Assert.Equal(new Term(FormulaOp.Constant, factor), Assert.Single(edge.Formula!));
                using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
                ExplainTrace.Write(fit, result, $"ship:{attribute}", writer);
                Assert.Contains("from=high:0 (Pulse Activated Nexus Invulnerability Core) effect=6719",
                    writer.ToString());
                Assert.Contains("matches final bits=True", writer.ToString());
            }
            // Hull, skill208/6807, hardener, damage control and loaded charge effects retain their identities.
            Assert.Equal(online.Edges.Where(e => e.EffectId is not (16 or 6719)),
                fit.Edges.Where(e => e.EffectId is not (16 or 6719)));
            foreach (var path in new[] { "high:0", "med:0", "med:1", "med:1/charge", "low:0" })
                Assert.Equal(baseline.Items[path], result.Items[path]);
            foreach (var attribute in new[] { 2535, 2788 })
                Assert.Equal(240000 * (1 + level * 0.1), result.Attribute("high:0", attribute), 8);
        }
    }
}
