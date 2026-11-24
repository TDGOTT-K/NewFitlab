using NEngine.Host.CombatReplay;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class ScenarioScriptTests
{
    [Fact]
    public void Observation_buffers_preserve_canonical_retained_strings_across_growth_and_owner_changes()
    {
        ScriptObservationJson.Buffer[] buffers = [new(), new()];
        var retained = new List<(string Expected, string Actual)>();
        foreach (var length in new[] { 0, 300000, 3, 600000, 1, 0 })
        foreach (var owner in new[] { "雪", "other" })
        {
            var snapshot = new ScriptSnapshot(length, owner, [],
                new { text = new string('界', length) + "🚀\n\"", value = -0d, big = ulong.MaxValue });
            var expected = ReplayJson.Text(snapshot);
            foreach (var buffer in buffers) retained.Add((expected, buffer.Text(snapshot)));
            foreach (var pair in retained) Assert.Equal(pair.Expected, pair.Actual);
        }
        foreach (var buffer in buffers)
        {
            buffer.Release();
            Assert.Equal(0, buffer.Capacity);
        }
    }
}
