using System.Text.Json.Nodes;
using NEngine.Check;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DerivedComparisonTests
{
    [Fact]
    public void MetadataNullsAndSyntheticChecksAloneCannotEarnReferencePassCredit()
    {
        var comparison = new DerivedComparison { ReferenceGaps = 1 };
        comparison.Require(true, "metadata"); comparison.Number("missing", null, null);
        var verdict = comparison.Finish("test", "test");
        Assert.Equal("no-ref", verdict.Verdict); Assert.Equal(0, verdict.Comparisons);
        var group = new DerivedGroup(); group.Add(verdict);
        Assert.Equal(0, group.Pass); Assert.Equal(1, group.NoRef); Assert.Equal(1, group.ReferenceGaps);
    }

    [Fact]
    public void NumericFailuresMissingFieldsAndExactScheduleChangesFailTheirOwnGroup()
    {
        foreach (var actual in new[] { "{\"cost\":3}", "{}" })
        {
            var comparison = new DerivedComparison();
            comparison.Numbers(JsonNode.Parse("{\"cost\":2}")!, JsonNode.Parse(actual), "source");
            var verdict = comparison.Finish("test", "capacitor-discrete");
            Assert.Equal("fail", verdict.Verdict); Assert.Equal(1, verdict.Comparisons);
            var group = new DerivedGroup(); group.Add(verdict);
            Assert.Equal(1, group.Fail); Assert.Equal(0, group.Pass);
        }
        var exact = new DerivedComparison(); exact.Number("time", 76.5, Math.BitIncrement(76.5), exact: true);
        Assert.Equal("fail", exact.Finish("test", "test").Verdict);
        var near = new DerivedComparison(); near.Number("value", 2, Math.BitIncrement(2));
        Assert.Equal("pass", near.Finish("test", "test").Verdict);
    }

    [Fact]
    public void EmptyReferenceGroupsHaveZeroCasesAndZeroCredit()
    {
        Assert.Contains("missile-application", DerivedCases.Groups);
        Assert.Contains("fighter-application", DerivedCases.Groups);
        var empty = new DerivedGroup();
        Assert.Equal(0, empty.Pass + empty.Fail + empty.NoRef + empty.Comparisons);
    }

    [Theory]
    [InlineData("derived/capacitor-discrete/repair-online")]
    [InlineData("derived/capacitor-discrete/propulsion-online")]
    [InlineData("derived/capacitor-discrete/shield-online")]
    [InlineData("derived/turret-application/artillery-0-active-Quake S-False-far")]
    [InlineData("derived/turret-application/hybrid-Merlin-125mm Railgun II-5-active-Spike S-True-far")]
    [InlineData("derived/turret-application/hybrid-Incursus-Light Neutron Blaster II-5-overload-Null S-True-near")]
    [InlineData("derived/sentry-application/sentry-23525-5-False-1-near-zero-transverse")]
    [InlineData("derived/mobile-drone-application/mobile-1201-5-False-1-dominix-auto-slower-far")]
    [InlineData("derived/mobile-drone-application/mobile-1201-5-False-1-dominix-auto-faster")]
    public void GroupedCheckerExecutesSelectedNativeReference(string id)
    {
        var verdict = Assert.Single(DerivedCases.Run(ScenarioStdioClient.Root, id, Shared.Data));
        Assert.Equal("pass", verdict.Verdict); Assert.Empty(verdict.Failures);
        Assert.True(verdict.Comparisons > 0);
    }
}
