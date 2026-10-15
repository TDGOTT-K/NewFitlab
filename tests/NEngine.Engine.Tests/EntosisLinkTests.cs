using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class EntosisLinkTests
{
    [Theory]
    [InlineData(34593)]
    [InlineData(34595)]
    [InlineData(40307)]
    [InlineData(40308)]
    [InlineData(40309)]
    [InlineData(40310)]
    public void OwnerRulingUsesFinalImpedanceWithoutBlockingAssistance(int typeId)
    {
        foreach (var hull in new[] { "Raven", "Phoenix" })
        {
            var name = Shared.Data.Name(Shared.Data.Type(typeId));
            var fit = Eft.Parse(Shared.Data, $"[{hull}, Entosis]\n{name}", SkillProfile.AllFive).Fit!;
            var baseline = FitCompiler.Compile(Shared.Data, fit, [854, 2116]).Evaluate();
            foreach (var state in Enum.GetValues<ModuleState>())
            {
                var compiled = FitCompiler.Compile(Shared.Data,
                    fit with { Modules = [fit.Modules[0] with { State = state }] }, [854, 2116]);
                var result = compiled.Evaluate();
                if (state == ModuleState.Overload)
                {
                    Assert.Contains(result.Issues, i => i.Code == "MODULE_STATE_UNSUPPORTED");
                    Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6063);
                    continue;
                }
                Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
                var live = state >= ModuleState.Active;
                var multiplier = hull == "Phoenix" ? 0.00001 : 1;
                Assert.Equal(multiplier, result.Attribute("high:0", 2754));
                // Existing multiplicative settlement can round near zero; this is a static rule check.
                Assert.Equal(live ? multiplier : 1, result.Attribute("ship", 2116), 15);
                Assert.Equal(0, result.Attribute("ship", 854));
                Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6063 && e.Target.Attribute == 854);
                var edges = compiled.Edges.Where(e => e.EffectId == 6063).ToArray();
                Assert.Equal(live ? 5 : 0, edges.Length);
                if (!live) continue;
                Assert.Equal(new[] { (1027, 211), (1028, 209), (1029, 210), (1030, 208), (2754, 2116) },
                    edges.Select(e => (e.Source.Attribute, e.Target.Attribute)));
                Assert.All(edges.Take(4), e => Assert.True(e.Penalized));
                Assert.Equal((ModifierOperation.PostMultiply, false), (edges[4].Operation, edges[4].Penalized));
                Assert.Equal(baseline.Attribute("ship", 211) * 2, result.Attribute("ship", 211));
            }
        }
    }

    [Fact]
    public void StaticCoverageRetainsEveryPublishedBearerAndRuntimeBoundary()
    {
        var effect = Shared.Data.Effect(6063);
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6063)).ToArray();
        Assert.Equal(new[] { 34593, 34595, 34826, 40307, 40308, 40309, 40310 }, bearers.Select(t => t.TypeId));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6063);
        Assert.Equal((EffectCoverageCategory.Handler, EffectCoverageStatus.Implemented),
            (entry.Category, entry.Status));
        Assert.Equal(bearers.Where(t => t.Published).Select(t => t.TypeId), entry.TypeIds);
        Assert.Contains("follow-up #613", entry.Reason);
        Assert.Contains("unimplemented runtime", entry.Reason);
        Assert.Equal(EffectCoverageCategory.Generic,
            EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(6104), out _));
    }
}
