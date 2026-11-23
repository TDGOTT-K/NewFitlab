using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DirectionalContactsTests
{
    [Fact]
    public async Task Query_filters_the_published_contacts_in_order_and_includes_boundaries()
    {
        var session = Open();
        try
        {
            var before = session.Frames(0, 0);
            var observation = ReplayJson.Bytes(session.Observe("red"));
            var recordBytes = session.RecordBytes;
            Assert.Equal(new[] { "apex", "cone-edge", "range-edge" },
                session.DirectionalContacts("red", 0, "observer", new(3, 0, 0), 5, 90));
            Assert.Equal(new[] { "apex", "range-edge" },
                session.DirectionalContacts("red", 0, "observer", new(double.Epsilon, 0, 0), 5, 0));
            Assert.Equal(new[] { "apex", "behind", "cone-edge", "outside", "range-edge" },
                session.DirectionalContacts("red", 0, "observer", new(1, 0, 0), 5, 360));
            Assert.Equal("apex", Assert.Single(
                session.DirectionalContacts("red", 0, "observer", new(1, 0, 0), 0, 90)));
            Assert.Equal(0, session.Revision);
            Assert.Equal(recordBytes, session.RecordBytes);
            Assert.Equal(ReplayJson.Bytes(before), ReplayJson.Bytes(session.Frames(0, 0)));
            Assert.Equal(observation, ReplayJson.Bytes(session.Observe("red")));
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(0, 5, 90, "direction")]
    [InlineData(double.PositiveInfinity, 5, 90, "direction")]
    [InlineData(1, double.NaN, 90, "rangeMetres")]
    [InlineData(1, -1, 90, "rangeMetres")]
    [InlineData(1, 5, -1, "coneDegrees")]
    [InlineData(1, 5, 361, "coneDegrees")]
    public async Task Invalid_geometry_is_rejected(double x, double range, double angle, string path)
    {
        var session = Open();
        try
        {
            var fault = Assert.Throws<ScenarioFault>(() =>
                session.DirectionalContacts("red", 0, "observer", new(x, 0, 0), range, angle));
            Assert.Equal(("INVALID_INPUT", path), (fault.Code, fault.Path));
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Query_requires_the_current_tick_and_an_owned_observer()
    {
        var session = Open();
        try
        {
            session.Step("step", 0);
            Assert.Equal("tick", Assert.Throws<ScenarioFault>(() =>
                session.DirectionalContacts("red", 0, "observer", new(1, 0, 0), 5, 90)).Path);
            Assert.Equal("observerId", Assert.Throws<ScenarioFault>(() =>
                session.DirectionalContacts("red", 1, "range-edge", new(1, 0, 0), 5, 90)).Path);
            Assert.Equal(1, session.Revision);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Script_queries_match_host_and_preserve_replay_state()
    {
        const string query = """
            module.exports.loop = () => {
              const q = Game.directionalContacts, axis = {x: 3, y: 0, z: 0};
              const observer = Game.ships.observer ? 'observer' : 'hidden';
              const first = q(observer, axis, 5, 90);
              first.push('fake');
              const results = [
                q(observer, axis, 5, 90),
                q(observer, {x: Number.MIN_VALUE, y: 0, z: 0}, 5, 0),
                q(observer, axis, 5, 360),
                q(observer, axis, 0, 90),
                q(observer, axis, 0, 0)
              ];
              console.log(JSON.stringify(results));
              console.log(JSON.stringify([
                ...['observer', 'hidden', 'missing', 'jita'].filter(id => id !== observer)
                  .map(id => q(id, axis, 5, 360)),
                q(), q({}, axis, 5, 90), q('', axis, 5, 90), q(observer, null, 5, 90),
                q(observer, {x: 1, y: 0}, 5, 90), q(observer, {x: '1', y: 0, z: 0}, 5, 90),
                q(observer, {x: 0, y: 0, z: 0}, 5, 90), q(observer, {x: Infinity, y: 0, z: 0}, 5, 90),
                q(observer, axis, -1, 90), q(observer, axis, NaN, 90), q(observer, axis, '5', 90),
                q(observer, axis, 5, -1), q(observer, axis, 5, 361), q(observer, axis, 5, Infinity)
              ]));
            };
            """;
        var session = Open(query);
        var control = Open("module.exports.loop = () => {};");
        try
        {
            var expected = new[] { ("red", "observer"), ("blue", "hidden") }.ToDictionary(p => p.Item1,
                p => new[] { (3d, 5, 90), (double.Epsilon, 5, 0), (3d, 5, 360), (3d, 0, 90), (3d, 0, 0) }
                    .Select(g => session.DirectionalContacts(p.Item1, 0, p.Item2, new(g.Item1, 0, 0),
                        g.Item2, g.Item3)).ToArray());
            Assert.DoesNotContain("hidden", expected["red"][2]);
            Assert.Contains("hidden", session.Frames(0, 0).Frames[0].Entities.Select(e => e.Id));
            var step = session.Step("query", 0);
            var record = Assert.Single(step.Records);
            Assert.Empty(record.Commands);
            Assert.Equal(2, record.Scripts.Count);
            foreach (var script in record.Scripts)
            {
                var result = JsonNode.Parse(ReplayJson.Bytes(script))!;
                Assert.Null(result["fault"]);
                Assert.Equal("keep", result["memory"]!["op"]!.GetValue<string>());
                var logs = result["logs"]!.Deserialize<string[]>()!;
                Assert.Equal(JsonSerializer.Serialize(expected[result["owner"]!.GetValue<string>()]), logs[0]);
                Assert.Equal(Enumerable.Repeat(-7, 3).Concat(Enumerable.Repeat(-10, 14)),
                    JsonSerializer.Deserialize<int[]>(logs[1]));
            }
            Assert.Equal(ReplayJson.Bytes(control.Step("query", 0).Frames), ReplayJson.Bytes(step.Frames));
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); await control.CloseAsync(); }
    }

    private static CombatReplaySession Open(string? query = null)
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, sandbox]\n\n200mm AutoCannon II, EMP S\n");
        var rows = new (string Id, string Team, int X, int Y)[]
        {
            ("observer", "red", 10, 0), ("range-edge", "blue", 15, 0), ("cone-edge", "blue", 13, 3),
            ("behind", "blue", 9, 0), ("apex", "blue", 10, 0), ("outside", "blue", 13, 4),
            ("far", "blue", 16, 0), ("hidden", "blue", 12, -2),
        };
        return CombatReplaySession.Open(Shared.Data, new(17, 5, [new("red", "Red", "#c44"),
            new("blue", "Blue", "#44c")], rows.Select(row => new ScenarioShip(row.Id, row.Team, row.Id, fit)).ToArray(),
            Setup: string.Concat(rows.Select(row => FormattableString.Invariant(
                $"setup.place('{row.Id}',[{row.X},{row.Y},0],[0,0,0]);"))),
            Grids: [new("near", new(8, -1, -6), new(18, 6, 6)), new("far", new(8, -6, -6), new(18, -1, 6))],
            Stations: [new("jita", 5_000_000, 185, 10)],
            Scripts: query is null ? null : new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["red"] = new Dictionary<string, string> { ["main.js"] = query },
                ["blue"] = new Dictionary<string, string> { ["main.js"] = query },
            }), new(Shared.Data) { ScriptSpeed = 0.01 });
    }
}
