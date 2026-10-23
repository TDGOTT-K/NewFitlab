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
        var assembly = typeof(CombatReplaySession).Assembly;
        var snapshotType = assembly.GetType("NEngine.Host.CombatReplay.ScriptSnapshot")!;
        object Snapshot(object pair) => Activator.CreateInstance(snapshotType,
            [1, "雪", Array.Empty<IReadOnlyDictionary<string, object?>>(), pair, null])!;
        var original = Snapshot(new { distance, transversal, angular, availability });
        var changed = Snapshot(Activator.CreateInstance(assembly.GetType("NEngine.Host.CombatReplay.ScriptRelative")!,
            [distance, transversal, angular, availability])!);
        var write = assembly.GetType("NEngine.Host.CombatReplay.ScriptObservationJson")!.GetMethod("Text",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        Assert.Equal(CanonicalObservationText(original), CanonicalObservationText(changed));
        Assert.Equal(CanonicalObservationText(changed), (string)write.Invoke(null, [changed])!);
    }
}
