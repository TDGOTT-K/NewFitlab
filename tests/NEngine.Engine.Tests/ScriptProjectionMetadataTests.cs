using System.Collections;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    private static object Published(CombatReplaySession session, string owner = "red")
    {
        var observed = session.Observe(owner);
        return observed.GetType().GetProperty("observation")!.GetValue(observed)!;
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, object?>> PublishedShips(object observation) =>
        (IReadOnlyList<IReadOnlyDictionary<string, object?>>)observation.GetType().GetProperty("Ships")!
            .GetValue(observation)!;

    [Fact]
    public async Task Cached_metadata_and_shared_shapes_keep_dynamic_values_and_historical_bytes()
    {
        var source = Input() with { Scripts = null };
        var fit = source.Ships[0].Fit;
        fit = fit with { Modules = [.. fit.Modules, fit.Modules[0] with { Index = 2 }] };
        var session = CombatReplaySession.Open(Shared.Data, source with
        {
            Ships = [source.Ships[0] with { Fit = fit, Name = "雪 Alpha 🚀" }, source.Ships[1],
                source.Ships[1] with { Id = "c", Name = "Gamma" }],
            Setup = source.Setup + "setup.lock('a','b');setup.setModuleState('a','high:0','active');"
                + "setup.setModuleTarget('a','high:0','b');",
            Commands = [new(1, "red", new("a", "unlock", Target: "b")),
                new(1, "red", new("a", "deactivate", Module: "high:0"))],
        });
        var before = Published(session);
        var bytes = ReplayJson.Bytes(before);
        var fields = PublishedShips(before);
        var unlockedShape = fields.Single(s => (string)s["id"]! == "c")["availability"];
        var lockedShape = fields.Single(s => (string)s["id"]! == "b")["availability"];
        Assert.NotSame(lockedShape, unlockedShape);
        Assert.Throws<NotSupportedException>(() => ((IDictionary)unlockedShape!).Add("secret", "leak"));
        try
        {
            var mine = Ship(Node(before), "a");
            Assert.Equal(new[] { "H1", "H3" }, mine["modules"]!.AsObject().Select(p => p.Key));
            Assert.Equal(fit.Modules[0].TypeId, mine["modules"]!["H3"]!["typeId"]!.GetValue<int>());
            Assert.True(mine["modules"]!["H1"]!["active"]!.GetValue<bool>());
            session.Step("advance", 0, 5);
            var after = Published(session);
            Assert.Equal(bytes, ReplayJson.Bytes(before));
            Assert.Same(unlockedShape, PublishedShips(after).Single(s => (string)s["id"]! == "b")["availability"]);
            Assert.Null(Ship(Node(after), "b")["hpPercent"]);
            Assert.False(Ship(Node(after), "a")["modules"]!["H1"]!["active"]!.GetValue<bool>());
            Assert.Null(Ship(Node(Published(session, "blue")), "a")["modules"]);
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); }
        Assert.Equal(bytes, ReplayJson.Bytes(before));
    }
}
