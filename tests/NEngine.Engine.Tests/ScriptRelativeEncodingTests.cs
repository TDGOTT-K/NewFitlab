using NEngine.Host.CombatReplay;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class ScenarioScriptTests
{
    [Theory]
    [InlineData(0, null, null)]
    [InlineData(1e-20, -0d, 1e20)]
    [InlineData(5000, 0.25, 0.00005)]
    public void Relative_encoding_matches_original_anonymous_shape(double distance, double? transversal,
        double? angular)
    {
        var availability = distance > 0 ? null : new { transversal = "notObserved", angular = "notObserved" };
        ScriptSnapshot Snapshot(object pair) => new(1, "雪", [], pair);
        var original = Snapshot(new { distance, transversal, angular, availability });
        var changed = Snapshot(new ScriptRelative(distance, transversal, angular, availability));
        Assert.Equal(ReplayJson.Text(original), ReplayJson.Text(changed));
        Assert.Equal(ReplayJson.Text(changed), ScriptObservationJson.Text(changed));
    }
}
