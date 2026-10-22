using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ArmorCommandBurstTests
{
    [Theory]
    [InlineData(42526), InlineData(43552), InlineData(88263)]
    public void ActualChargeSelectsReceiverEdgesWithoutChangingSourceValues(int type)
    {
        foreach (var charge in new[] { 42832, 42833, 42834 })
        {
            var name = Shared.Data.Name(Shared.Data.Type(type));
            var ammo = Shared.Data.Name(Shared.Data.Type(charge));
            var parsed = Eft.Parse(Shared.Data, $"[Prophecy, Armor]\n{name}, {ammo}\n"
                + "Small Armor Repairer II\nSmall Armor Repairer II /offline\n"
                + "Small Remote Armor Repairer II\nSmall Shield Booster II", SkillProfile.AllFive);
            Assert.Empty(parsed.Errors);
            var input = parsed.Fit!;
            var online = FitCompiler.Compile(Shared.Data, input);
            Assert.DoesNotContain(online.Edges, e => e.EffectId == 6732);
            var active = FitCompiler.Compile(Shared.Data, input with
                { Modules = input.Modules.Select(m => m.TypeId == type ? m with
                    { State = ModuleState.Active } : m).ToArray() });
            var source = Assert.Single(active.Items, i => i.TypeId == type);
            var edges = active.Edges.Where(e => e.EffectId == 6732).ToArray();
            Assert.Equal(charge == 42832 ? 4 : charge == 42833 ? 6 : 1, edges.Length);
            foreach (var edge in edges)
            {
                Assert.Equal((source.Index, 2469, ModifierOperation.PostPercent),
                    (edge.Source.Item, edge.Source.Attribute, edge.Operation));
                var target = active.Items[edge.Target.Item];
                Assert.True(charge == 42833 ? target.Kind == ItemKind.Module
                    && edge.Target.Attribute is 6 or 73 : target.Kind == ItemKind.Hull);
            }
            Assert.Equal(online.Evaluate().Items["high:0"], active.Evaluate().Items["high:0"]);
        }
    }

    [Fact]
    public void UnloadedInactiveAndMultipleSourcesDoNotGainReceiverEdges()
    {
        var parsed = Eft.Parse(Shared.Data, "[Prophecy, Armor]\n"
            + "Armor Command Burst I, Armor Energizing Charge", SkillProfile.AllFive);
        var input = parsed.Fit!;
        var source = input.Modules[0] with { State = ModuleState.Active };
        foreach (var modules in new FitModule[][] {
                     [source with { ChargeTypeId = null }], [source with { State = ModuleState.Offline }],
                     [source, source with { Index = 1, TypeId = 43552 }],
                     [source, source with { Index = 1, TypeId = 42529, ChargeTypeId = 42694 }] })
            Assert.DoesNotContain(FitCompiler.Compile(Shared.Data, input with { Modules = modules }).Edges,
                e => e.EffectId == 6732);
    }

    [Fact]
    public void AllThreeWeightedReferencesRemainResidualRatherThanWholeEffectCoverage()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6732);
        Assert.Equal((EffectCoverageCategory.Handler, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 42526, 43552, 88263 }, entry.TypeIds);
        Assert.Contains("partial bounded static self-reception", entry.Reason);
        Assert.Contains("all three weighted references remain residual", entry.Reason);
    }
}
