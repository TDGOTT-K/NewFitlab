using System.Text;
using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Scripting;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class ScenarioScriptTests
{
    private static ScenarioGrid[] TwoGrids(double edge = 5100) =>
        [new("arena", new(-10000, -10000, -10000), new(edge, 10000, 10000)),
         new("other", new(edge, -10000, -10000), new(20000, 10000, 10000))];
    private static JsonNode Snapshot(CombatReplaySession session) => Node(session.Observe("red"))["observation"]!;
    private static JsonNode Ship(JsonNode snapshot, string id) => snapshot["ships"]!.AsArray()
        .Single(s => s!["id"]!.GetValue<string>() == id)!;
    private static JsonNode RunSnapshot(JsonNode snapshot, string body)
    {
        using var script = new ScenarioScript(Encoding.UTF8.GetString(ReplayJson.Bytes(
            Bundle("module.exports.loop=()=>{" + body + "};"))), 17, 0.01);
        var tick = script.Tick(snapshot.ToJsonString());
        Assert.False(tick.Limited);
        var output = JsonNode.Parse(tick.Serialized!)!;
        Assert.Null(output["fault"]);
        Assert.Empty(output["commands"]!.AsArray());
        return JsonNode.Parse(output["memory"]!.GetValue<string>())!;
    }

    [Fact]
    public void Owned_docked_ships_remain_available_to_scripts()
    {
        var snapshot = JsonNode.Parse("{\"time\":1,\"owner\":\"red\",\"ships\":[{"
            + "\"id\":\"a\",\"name\":\"Alpha\",\"owner\":\"red\",\"kind\":\"ship\","
            + "\"state\":\"docked\",\"modules\":[]}]}")!;
        var memory = RunSnapshot(snapshot, "Memory.ship=Game.ships.Alpha.id;");
        Assert.Equal("a", memory["ship"]!.GetValue<string>());
    }

    [Fact]
    public async Task Docked_enemy_is_removed_from_owner_visibility_until_undock()
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, station]\nExpanded Cargohold II\n\n\n"
            + "200mm AutoCannon II, EMP S");
        var input = new ScenarioInput(17, 12,
            [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")],
            [new("a", "red", "Alpha", fit), new("b", "blue", "Beta", fit)],
            [new(1, "red", new("a", "dock", Target: "jita")),
             new(12, "red", new("a", "undock"))],
            Setup: "setup.place('a',[0,0,0],[0,0,0]);setup.place('b',[0,0,0],[0,0,0]);",
            Stations: [new("jita", 5_000_000, 185, 10)]);
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Assert.Equal(2, Node(session.Observe("blue"))["observation"]!["ships"]!.AsArray().Count);
            session.Step("dock", 0, 1);
            var blue = Node(session.Observe("blue"));
            var red = Node(session.Observe("red"));
            Assert.Single(blue["observation"]!["ships"]!.AsArray());
            Assert.Equal("b", blue["observation"]!["ships"]![0]! ["id"]!.GetValue<string>());
            Assert.Single(red["observation"]!["ships"]!.AsArray());
            Assert.Equal("a", red["observation"]!["ships"]![0]!["id"]!.GetValue<string>());
            var hidden = RunSnapshot(blue["observation"]!, """
                const s=Game.ships.Beta, enemy=Game.getObjectById('a');
                Memory.lookup=enemy; Memory.find=s.system.find(FIND_SHIPS).length;
                Memory.overview=s.system.overview(FIND_SHIPS).length;
                Memory.range=s.pos.findInRange(FIND_SHIPS,1e20).length;
                Memory.relative=Object.keys(s.relative).join(',');
                """);
            Assert.Null(hidden["lookup"]);
            Assert.Equal(1, hidden["find"]!.GetValue<int>());
            Assert.Equal(1, hidden["overview"]!.GetValue<int>());
            Assert.Equal(1, hidden["range"]!.GetValue<int>());
            Assert.Equal("b", hidden["relative"]!.GetValue<string>());

            session.Step("undock", 1, 11);
            var visible = Node(session.Observe("blue"));
            Assert.Equal(2, visible["observation"]!["ships"]!.AsArray().Count);
            var restored = RunSnapshot(visible["observation"]!, """
                const s=Game.ships.Beta, enemy=Game.getObjectById('a');
                Memory.lookup=enemy && enemy.id; Memory.find=s.system.find(FIND_SHIPS).length;
                """);
            Assert.Equal("a", restored["lookup"]!.GetValue<string>());
            Assert.Equal(2, restored["find"]!.GetValue<int>());
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Private_fields_are_null_and_only_completed_locks_reveal_percentages(bool locked)
    {
        var input = Input() with { Scripts = null, Setup = Input().Setup
            + "setup.setFractions('b',{shield:0.5,armor:0.25,hull:0.75});"
            + (locked ? "setup.lock('a','b');" : "") };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var snapshot = Snapshot(session);
            var enemy = Ship(snapshot, "b"); var mine = Ship(snapshot, "a");
            foreach (var field in new[] { "hp", "cap", "modules", "locks", "locking", "signatureRadius",
                "heat", "weaponGroups", "maneuver" })
            {
                Assert.Null(enemy[field]);
                Assert.Equal("notObserved", enemy["availability"]![field]!.GetValue<string>());
            }
            Assert.NotNull(mine["hp"]); Assert.NotNull(mine["cap"]); Assert.NotNull(mine["modules"]);
            if (locked) Assert.Equal(new[] { 50d, 25d, 75d },
                enemy["hpPercent"]!.AsArray().Select(n => n!.GetValue<double>()));
            else Assert.Null(enemy["hpPercent"]);
            Assert.Equal(5000, enemy["relative"]!["a"]!["distance"]!.GetValue<double>());
            var memory = RunSnapshot(snapshot, """
                const s=Game.ships.Alpha, system=s.system, enemy=Game.getObjectById('b');
                Memory.same=system.find(FIND_SHIPS).every((o,i)=>o===system.overview(FIND_SHIPS)[i]);
                Memory.hostile=system.find(FIND_HOSTILE_SHIPS).map(o=>o.id);
                Memory.mine=system.find(FIND_MY_SHIPS).map(o=>o.id);
                Memory.range=s.pos.findInRange(FIND_HOSTILE_SHIPS,5000).map(o=>o.id);
                enemy.hpPercent && (enemy.hpPercent[0]=999);
                Memory.hp=enemy.hpPercent;
                Memory.frozen=Object.isFrozen(enemy.availability) && Object.isFrozen(enemy.relative.a);
                """);
            Assert.True(memory["same"]!.GetValue<bool>()); Assert.True(memory["frozen"]!.GetValue<bool>());
            Assert.Equal("b", memory["hostile"]![0]!.GetValue<string>());
            Assert.Equal("a", memory["mine"]![0]!.GetValue<string>());
            Assert.Equal("b", memory["range"]![0]!.GetValue<string>());
            if (locked) Assert.Equal(50, memory["hp"]![0]!.GetValue<double>());
        }
        finally { await session.CloseAsync(); }
    }
    [Fact]
    public async Task Leaving_grid_removes_lookup_queries_references_and_hidden_events()
    {
        var input = Input() with { Scripts = null, Grids = TwoGrids(), Setup =
            "setup.place('b',[5000,0,0],[300,0,0]);setup.lock('a','b');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Assert.Equal(2, Snapshot(session)["ships"]!.AsArray().Count);
            session.Step("move", 0, 2);
            var snapshot = Snapshot(session);
            Assert.Single(snapshot["ships"]!.AsArray());
            Assert.Empty(Ship(snapshot, "a")["locks"]!.AsArray());
            Assert.DoesNotContain("\"b\"", snapshot.ToJsonString());
            Assert.DoesNotContain("\"b\"", Node(session.Observe("red"))["entities"]!.ToJsonString());
            var memory = RunSnapshot(snapshot, """
                const s=Game.ships.Alpha;
                Memory.hidden=Game.getObjectById('b');
                Memory.find=s.system.find(FIND_HOSTILE_SHIPS).length;
                Memory.overview=s.system.overview(FIND_HOSTILE_SHIPS).length;
                Memory.range=s.pos.findInRange(FIND_HOSTILE_SHIPS,1e20).length;
                """);
            Assert.Null(memory["hidden"]);
            foreach (var key in new[] { "find", "overview", "range" }) Assert.Equal(0, memory[key]!.GetValue<int>());
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); }
    }
    [Fact]
    public async Task Concurrent_observe_uses_only_its_published_tick()
    {
        var session = CombatReplaySession.Open(Shared.Data, Input("module.exports.loop=()=>{while(true){}};")
            with { Grids = TwoGrids(), Setup = "setup.place('b',[5000,0,0],[300,0,0]);" });
        var step = Task.Run(() => session.Step("advance", 0, 30, 30000));
        try
        {
            do
            {
                var observed = Node(session.Observe("red"));
                var tick = observed["tick"]!.GetValue<int>();
                var frame = session.Frames(tick, tick).Frames[0];
                var visible = frame.Entities.Single(e => e.Id == "b").Pos[0] < 5100;
                Assert.Equal(tick, observed["observation"]!["time"]!.GetValue<int>());
                Assert.Equal(visible ? 2 : 1, observed["observation"]!["ships"]!.AsArray().Count);
                await Task.Delay(1, TestContext.Current.CancellationToken);
            } while (!step.IsCompleted);
            Assert.Equal(30, (await step).Tick);
        }
        finally { session.Cancel(); try { await step; } finally { await session.CloseAsync(); } }
    }
    [Fact]
    public async Task Visibility_is_union_of_owned_grids_not_distance_or_standings()
    {
        var input = Input() with { Scripts = null, Grids = TwoGrids(1000),
            Ships = Input().Ships.Append(new("c", "red", "Gamma", Input().Ships[1].Fit)).ToArray(),
            Setup = "setup.place('b',[15000,0,0],[0,0,0]);setup.place('c',[19000,0,0],[0,0,0]);" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Assert.Equal(3, Snapshot(session)["ships"]!.AsArray().Count);
            Assert.NotNull(Ship(Snapshot(session), "b"));
        }
        finally { await session.CloseAsync(); }
        var hidden = CombatReplaySession.Open(Shared.Data, input with { Ships = Input().Ships,
            Setup = "setup.place('b',[15000,0,0],[0,0,0]);" });
        try { Assert.Single(Snapshot(hidden)["ships"]!.AsArray()); }
        finally { await hidden.CloseAsync(); }
    }
    [Fact]
    public void Grid_admission_rejects_invalid_topology()
    {
        foreach (var grids in new[] { new[] { TwoGrids()[0], TwoGrids()[0] },
            new[] { new ScenarioGrid("bad", new(0, 0, 0), new(-1, 1, 1)) },
            new[] { new ScenarioGrid("bad", new(0, 0, 0), new(0, 0, 0)) } })
            Assert.Equal("INVALID_INPUT", Assert.Throws<ScenarioFault>(() =>
                CombatReplaySession.Open(Shared.Data, Input() with { Scripts = null, Grids = grids })).Code);
    }
    [Theory]
    [InlineData(19000, 5100, true)]
    [InlineData(21000, 20000, false)]
    public async Task Half_open_grid_edges_and_unassigned_space_do_not_share_visibility(int mine, int other,
        bool visible)
    {
        var session = CombatReplaySession.Open(Shared.Data, Input() with { Scripts = null, Grids = TwoGrids(),
            Setup = $"setup.place('a',[{mine},0,0],[0,0,0]);setup.place('b',[{other},0,0],[0,0,0]);" });
        try { Assert.Equal(visible ? 2 : 1, Snapshot(session)["ships"]!.AsArray().Count); }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Pending_lock_and_unlock_do_not_grant_enemy_hitpoints()
    {
        var session = CombatReplaySession.Open(Shared.Data, Input() with { Scripts = null,
            Commands = [new(1, "blue", new("b", "lock", Target: "a"))] });
        try
        {
            session.Apply("lock", 0, "red", [new("a", "lock", Target: "b")]);
            session.Step("pending", 1);
            Assert.NotEmpty(Ship(Snapshot(session), "a")["locking"]!.AsArray());
            Assert.Null(Ship(Snapshot(session), "b")["hpPercent"]);
            Assert.DoesNotContain(Snapshot(session)["events"]!.AsArray(),
                e => e!["sourceId"]?.GetValue<string>() == "b");
            session.Step("locked", 2, 10);
            Assert.NotNull(Ship(Snapshot(session), "b")["hpPercent"]);
            session.Apply("unlock", 3, "red", [new("a", "unlock", Target: "b")]);
            session.Step("unlocked", 4);
            Assert.Null(Ship(Snapshot(session), "b")["hpPercent"]);
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task Enemy_drones_are_observed_only_in_space_and_on_an_owned_grid(bool deployed, bool onGrid)
    {
        var input = Input() with { Scripts = null, Grids = TwoGrids(10000),
            Ships = [Input().Ships[0], Input().Ships[1] with { Fit = CombatReplaySessionTests.Fit(
                "[Vexor, drones]\n\n\n\nHobgoblin II x1\n") }],
            Setup = "setup.place('b',[" + (onGrid ? "5000" : "15000") + ",0,0],[0,0,0]);"
                + (deployed ? "setup.lock('b','a');setup.setDroneState('b','drone:0',1);"
                    + "setup.setDroneTarget('b','drone:0','a');" : "") };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var snapshot = Snapshot(session);
            var drones = snapshot["ships"]!.AsArray().Where(s => s!["kind"]!.GetValue<string>() == "drone").ToArray();
            Assert.Equal(deployed && onGrid ? 1 : 0, drones.Length);
            if (drones.Length > 0)
            {
                Assert.Null(drones[0]!["hp"]); Assert.Null(drones[0]!["cap"]);
                Assert.Null(drones[0]!["modules"]);
                Assert.Equal(drones[0]!["id"]!.GetValue<string>(),
                    Ship(snapshot, "b")["drones"]![0]!.GetValue<string>());
                var result = RunSnapshot(Node(session.Observe("blue"))["observation"]!, """
                    const d=Game.getObjectById(Game.ships.Beta.drones[0]);
                    Memory.unsupported=[d.approach('a'),d.lockTarget('a'),d.unlockTarget('a'),d.stop()]
                      .every(r=>r===ERR_UNSUPPORTED);
                    """);
                Assert.True(result["unsupported"]!.GetValue<bool>());
            }
        }
        finally { await session.CloseAsync(); }
    }
}
