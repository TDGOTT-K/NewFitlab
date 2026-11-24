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

    [Fact]
    public async Task Direct_observation_writer_matches_canonical_bytes_for_each_owner()
    {
        var source = Input();
        var input = source with { Ships = source.Ships.Select(ship => ship with
            { Name = ship.Id == "a" ? "雪 Alpha 🚀" : "Beta" }).ToArray() };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            foreach (var owner in new[] { "red", "blue" })
            {
                var observed = session.Observe(owner);
                var snapshot = (ScriptSnapshot)observed.GetType().GetProperty("observation")!.GetValue(observed)!;
                var canonical = ReplayJson.Text(snapshot);
                var direct = ScriptObservationJson.Text(snapshot);
                Assert.Equal(Encoding.UTF8.GetBytes(canonical), Encoding.UTF8.GetBytes(direct));
            }
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public void Direct_observation_writer_preserves_null_empty_and_large_integer_values()
    {
        IReadOnlyDictionary<string, object?> ship = new Dictionary<string, object?>
        {
            ["unicode"] = "雪 🚀 " + (char)34 + (char)10,
            ["empty"] = Array.Empty<string>(),
            ["nested"] = new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?>
                {
                    ["z"] = ulong.MaxValue,
                    ["a"] = new object?[] { 9_007_199_254_740_993L, 0.125, null },
                }),
            ["nullable"] = null,
        };
        var snapshot = new ScriptSnapshot(31, "owner-α", Array.AsReadOnly(new[] { ship }), Array.Empty<object>());
        var canonical = ReplayJson.Text(snapshot);
        var direct = ScriptObservationJson.Text(snapshot);
        Assert.Equal(Encoding.UTF8.GetBytes(canonical), Encoding.UTF8.GetBytes(direct));
    }

    [Theory]
    [InlineData(1e200)]
    [InlineData(1e-200)]
    public async Task Displaced_contact_at_inclusive_range_is_serialized_for_the_next_tick(double offset)
    {
        const string source = "module.exports.loop=()=>{Memory.distance=Game.getObjectById('b').relative.a.distance;};";
        var move = new ReplayCommand("b", "displaceAfter") { Displacement = new(new(offset, 0, 0), 250_000) };
        var input = Input(source, 2) with { Setup = null, Commands = [new(1, "blue", move)] };
        var session = CombatReplaySession.Open(Shared.Data, input, new(Shared.Data) { ScriptSpeed = 0.01 });
        try
        {
            session.Step("displace", 0);
            var contact = Assert.Single(session.DirectionalContacts("red", 1, "a", new(1, 0, 0), offset, 0));
            Assert.Equal("b", contact);
            var distance = Ship(Snapshot(session), contact)["relative"]!["a"]!["distance"]!.GetValue<double>();
            Assert.Equal(offset, distance);
            Assert.Equal(2, Assert.Single(session.Step("observe", 1).Frames).Tick);
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.Equal(distance, memory["distance"]!.GetValue<double>());
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(5000, 0.25)]
    [InlineData(1e149, 1e6)]
    [InlineData(1e149, 1e160)]
    [InlineData(1e-150, 1e-10)]
    [InlineData(1e-150, 1e-20)]
    [InlineData(1e-150, 1e-175)]
    [InlineData(7.888609052210118e-31, double.Epsilon)] // 2^-100
    public async Task Contact_motion_serializes_and_reaches_the_next_script_tick(double offset, double speed)
    {
        const string source = "module.exports.loop=()=>{Memory.relative=Game.getObjectById('b').relative.a;};";
        var setup = FormattableString.Invariant($"setup.place('b',[{offset:R},0,0],[1,{speed:R},0]);");
        var session = CombatReplaySession.Open(Shared.Data, Input(source) with { Setup = setup },
            new(Shared.Data) { ScriptSpeed = 0.01 });
        try
        {
            var relative = Ship(Snapshot(session), "b")["relative"]!["a"]!;
            Assert.Equal(1, relative["distance"]!.GetValue<double>() / offset, 14);
            Assert.Equal(1, relative["transversal"]!.GetValue<double>() / speed, 14);
            Assert.Equal(1, relative["angular"]!.GetValue<double>() / (speed / offset), 14);
            Assert.Null(relative["availability"]);
            Assert.Equal(1, Assert.Single(session.Step("observe", 0).Frames).Tick);
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.True(JsonNode.DeepEquals(relative, memory["relative"]));
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(double.Epsilon)]
    public async Task Initial_contact_motion_serializes_with_overflowing_radial_difference(double speed)
    {
        var setup = "setup.place('a',[0,0,0],[-1e308,0,0]);"
            + FormattableString.Invariant($"setup.place('b',[1,0,0],[1e308,{speed:R},0]);");
        await AssertInitialContactMotion(setup, 1, speed, speed);
    }

    [Fact]
    public async Task Initial_contact_motion_serializes_with_overflowing_diagonal_radial_difference()
    {
        const string setup = "setup.place('a',[0,0,0],[-3*2**1021,-4*2**1021,0]);"
            + "setup.place('b',[3,4,0],[3*2**1021,4*2**1021,5]);";
        await AssertInitialContactMotion(setup, 5, 5, 1);
    }

    private static async Task AssertInitialContactMotion(string setup, double distance, double speed, double angular)
    {
        var session = CombatReplaySession.Open(Shared.Data, Input() with { Setup = setup },
            new(Shared.Data) { ScriptSpeed = 0.01 });
        try
        {
            var snapshot = Snapshot(session);
            Assert.Equal(0, snapshot["time"]!.GetValue<int>());
            var relative = Ship(snapshot, "b")["relative"]!["a"]!;
            Assert.Equal(distance, relative["distance"]!.GetValue<double>());
            Assert.Equal(speed, relative["transversal"]!.GetValue<double>());
            Assert.Equal(angular, relative["angular"]!.GetValue<double>());
        }
        finally { await session.CloseAsync(); }
    }

    private static JsonNode Ship(JsonNode snapshot, string id) => snapshot["ships"]!.AsArray()
        .Single(s => s!["id"]!.GetValue<string>() == id)!;
    private static JsonNode RunSnapshot(JsonNode snapshot, string body)
    {
        using var script = new ScenarioScript(Encoding.UTF8.GetString(ReplayJson.Bytes(
            Bundle("module.exports.loop=()=>{" + body + "};"))), 17, 0.01);
        var tick = script.Tick(snapshot.ToJsonString());
        Assert.False(tick.Limited); var output = JsonNode.Parse(tick.Serialized!)!;
        Assert.Null(output["fault"]); Assert.Empty(output["commands"]!.AsArray());
        return JsonNode.Parse(output["memory"]!.GetValue<string>())!;
    }

    [Theory]
    [InlineData(false), InlineData(true)]
    public async Task Station_lifecycle_facts_reach_only_the_owner_at_the_published_times(bool observer)
    {
        const string source = "module.exports.loop=()=>{Memory.facts=(Memory.facts||[]).concat("
            + "Game.events.filter(e=>['docked','resupplied','undocked'].includes(e.kind))"
            + ".map(e=>({...e,tick:Game.time})));Memory.ship=Object.values(Game.ships)[0].id;};";
        var input = Input(source, 13);
        input = input with { Ships = input.Ships.Select(s => s with { Fit = input.Ships[0].Fit }).ToArray(),
            Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
                { ["red"] = Bundle(source), ["blue"] = Bundle(source) },
            Stations = [new("jita", 5_000_000, 185, 10)], Commands =
                [new(1, "red", new("a", "dock", Target: "jita")),
                 new(2, "red", new("a", "resupply", Quantity: 7)), new(12, "red", new("a", "undock"))] };
        if (observer) input = input with { Ships = [.. input.Ships, new("c", "red", "Gamma", input.Ships[0].Fit)] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            for (var tick = 1; tick <= 13; tick++)
            {
                var frame = session.Step("tick-" + tick, session.Revision).Frames.Single();
                var snapshot = Snapshot(session); Assert.NotNull(Ship(snapshot, "a"));
                var expected = frame.Events.Where(e => e.TargetId == "jita")
                    .Select(e => new { e.TimeUs, e.Kind, e.SourceId, e.TargetId }).ToArray();
                var actual = snapshot["events"]!.AsArray().Where(e => e!["targetId"]?.GetValue<string>() == "jita");
                Assert.True(JsonNode.DeepEquals(Node(expected), Node(actual)));
                Assert.Empty(Node(session.Observe("blue"))["observation"]!["events"]!.AsArray());
            }
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.Equal("a", memory["ship"]!.GetValue<string>());
            Assert.Equal(new[] { (1, "docked", 1L), (7, "resupplied", 6_000_001L), (12, "undocked", 11_000_001L) },
                memory["facts"]!.AsArray().Select(e => (e!["tick"]!.GetValue<int>(),
                    e["kind"]!.GetValue<string>(), e["timeUs"]!.GetValue<long>())));
            Assert.Empty(JsonNode.Parse(Node(session.Observe("blue"))["memory"]!.GetValue<string>())!["facts"]!
                .AsArray());
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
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
                "heat", "weaponGroups", "maneuver", "maxLockedTargets", "lockSlotsUsed" })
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
    [Theory, InlineData(false, 0), InlineData(true, 0), InlineData(true, 300)]
    public async Task Leaving_grid_or_docking_removes_lookup_queries_references_and_hidden_events(bool dock, int drift)
    {
        var session = CombatReplaySession.Open(Shared.Data, Input() with { Scripts = null, Grids = TwoGrids(),
            Ships = [Input().Ships[0], Input().Ships[1] with { Fit = Input().Ships[0].Fit }],
            Stations = dock ? [new("jita", 5_000_000, 185, 10)] : null,
            Commands = dock ? [new(1, "blue", new("b", "dock", Target: "jita")),
                new(2, "blue", new("b", "resupply", Quantity: 7)), new(12, "blue", new("b", "undock"))] : null,
            Setup = "setup.place('b',[5000,0,0],[" + (dock ? "0" : "300") + ",0,0]);setup.lock('a','b');"
                + $"setup.place('a',[5000,0,0],[{drift},0,0]);setup.setModuleTarget('a','high:0','b');" });
        try
        {
            Assert.Equal(2, Snapshot(session)["ships"]!.AsArray().Count);
            session.Step("hide", 0, 7); var snapshot = Snapshot(session);
            Assert.Single(snapshot["ships"]!.AsArray()); Assert.Empty(Ship(snapshot, "a")["locks"]!.AsArray());
            Assert.DoesNotContain("\"b\"", snapshot.ToJsonString());
            Assert.DoesNotContain("\"b\"", Node(session.Observe("red"))["entities"]!.ToJsonString());
            var memory = RunSnapshot(snapshot, """
                const s=Game.ships.Alpha, sys=s.system; Memory.hidden=Game.getObjectById('b');
                Memory.find=sys.find(FIND_HOSTILE_SHIPS).length;Memory.overview=sys.overview(FIND_HOSTILE_SHIPS).length;
                Memory.range=s.pos.findInRange(FIND_HOSTILE_SHIPS,1e20).length;
                """);
            Assert.Null(memory["hidden"]);
            foreach (var key in new[] { "find", "overview", "range" }) Assert.Equal(0, memory[key]!.GetValue<int>());
            if (dock) {
                var own = Node(session.Observe("blue"))["observation"]!;
                Assert.Equal("docked", Ship(own, "b")["state"]!.GetValue<string>());
                Assert.True(RunSnapshot(own, "Memory.own=Game.getObjectById('b')===Game.ships.Beta;")["own"]!
                    .GetValue<bool>());
                session.Step("undock", 1, 5); snapshot = Snapshot(session);
                Assert.Equal(drift == 0 ? 2 : 1, snapshot["ships"]!.AsArray().Count);
                Assert.Equal(drift == 0 ? "b" : null,
                    RunSnapshot(snapshot, "Memory.id=Game.getObjectById('b')?.id ?? null;")["id"]?.GetValue<string>());
            }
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
                "[Vexor, drones]\n\n\n200mm AutoCannon II, EMP S\n\nHobgoblin II x1\n") }],
            Stations = [new("drone-1", 5_000_000, 185)],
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
                Assert.NotEqual("drone-1", drones[0]!["id"]!.GetValue<string>());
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
