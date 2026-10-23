using System.Reflection;
using NEngine.Host.CombatReplay;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class ScenarioScriptTests
{
    [Fact]
    public void Observation_buffers_preserve_canonical_retained_strings_across_growth_and_owner_changes()
    {
        var assembly = typeof(CombatReplaySession).Assembly;
        var type = assembly.GetType("NEngine.Host.CombatReplay.ScriptObservationJson+Buffer")!;
        var buffers = new[] { Activator.CreateInstance(type)!, Activator.CreateInstance(type)! };
        var write = type.GetMethod("Text", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var retained = new List<(string Expected, string Actual)>();
        foreach (var length in new[] { 0, 300000, 3, 600000, 1, 0 })
        foreach (var owner in new[] { "雪", "other" })
        {
            var snapshot = Activator.CreateInstance(assembly.GetType("NEngine.Host.CombatReplay.ScriptSnapshot")!,
                [length, owner, Array.Empty<IReadOnlyDictionary<string, object?>>(),
                    new { text = new string('界', length) + "🚀\n\"", value = -0d, big = ulong.MaxValue }, null])!;
            var expected = CanonicalObservationText(snapshot);
            foreach (var buffer in buffers) retained.Add((expected, (string)write.Invoke(buffer, [snapshot])!));
            foreach (var pair in retained) Assert.Equal(pair.Expected, pair.Actual);
        }
        foreach (var buffer in buffers)
        {
            type.GetMethod("Release", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(buffer, null);
            Assert.Equal(0, type.GetProperty("Capacity", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(buffer));
        }
    }
}
