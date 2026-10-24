using System.Text.Json;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    [Fact]
    public async Task Fixed_rows_keep_dictionary_view_order_transport_and_historical_snapshots()
    {
        var input = Input() with { Scripts = null };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var snapshot = Published(session);
            var retained = ReplayJson.Bytes(snapshot);
            foreach (var row in PublishedShips(snapshot))
            {
                Assert.Equal("ScriptShip", row.GetType().Name);
                Assert.False(row is IDictionary<string, object?>);
                var original = row.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
                Assert.Equal(26, row.Count);
                Assert.Equal(original.Keys, row.Keys);
                Assert.Equal(original.Values, row.Values);
                Assert.Equal(JsonSerializer.Serialize(original, FitEvalContract.Json),
                    JsonSerializer.Serialize(row, FitEvalContract.Json));
                Assert.Equal(ReplayJson.Bytes(original), ReplayJson.Bytes(row));
                foreach (var pair in original)
                {
                    Assert.True(row.ContainsKey(pair.Key));
                    Assert.True(row.TryGetValue(pair.Key, out var value));
                    Assert.Equal(pair.Value, value);
                }
                Assert.False(row.TryGetValue("hidden", out var missing));
                Assert.Null(missing);
                Assert.Throws<KeyNotFoundException>(() => row["hidden"]);
            }
            var memory = RunSnapshot(Node(snapshot), """
                const ship=Game.ships.Alpha;
                const keys=Object.keys(ship);
                Memory.sorted=keys.slice(0,26).every((k,i,a)=>i===0||a[i-1]<k);
                Memory.descriptors=keys.filter(k=>k!=='memory').every(k=>{
                  const d=Object.getOwnPropertyDescriptor(ship,k);
                  return d.enumerable&&!d.writable&&!d.configurable;
                });
                Memory.memory=Object.getOwnPropertyDescriptor(ship,'memory').enumerable;
                Memory.frozen=Object.isFrozen(ship)&&Object.isFrozen(ship.relative.a);
                """);
            Assert.True(memory["sorted"]!.GetValue<bool>());
            Assert.True(memory["descriptors"]!.GetValue<bool>());
            Assert.False(memory["memory"]!.GetValue<bool>());
            Assert.True(memory["frozen"]!.GetValue<bool>());
            session.Step("advance-row", session.Revision, 2);
            Assert.Equal(retained, ReplayJson.Bytes(snapshot));
        }
        finally { await session.CloseAsync(); }
    }
}
