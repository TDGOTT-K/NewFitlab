using System.Text.Json;
using NEngine.Check;
using NEngine.Host.CombatReplay;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Space;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class WarpTravelTests
{
    private static string Root => Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
    private static JsonDocument Reference(string suffix)
    {
        CombatProvenance.ValidateWarpAudits(Root);
        return JsonDocument.Parse(File.ReadAllText(
            Path.Combine(Root, "cases/ref/legacy/warp-travel/warp-audit-" + suffix + ".json")));
    }
    private static ScenarioInput Input(double range = 0, bool disrupt = false) => new(17, 41,
        [new("red", "Red", "#f00"), new("blue", "Blue", "#00f")],
        [new("alpha", "red", "A", CombatReplaySessionTests.Fit("[Rifter, warp]\n")),
            new("beacon", "red", "B", CombatReplaySessionTests.Fit("[Rifter, endpoint]\n")),
            new("tackler", "blue", "T", CombatReplaySessionTests.Fit("[Rifter, tackle]\n\nWarp Disruptor I\n"))],
        Commands: disrupt ? [new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000,
            Range: range)), new(1, "blue", new("tackler", "lock", Target: "alpha", TimeUs: 1_000_000)),
            new(2, "blue", new("tackler", "activate", "med:0", "alpha", TimeUs: 2_000_000)),
            new(9, "blue", new("tackler", "deactivate", "med:0", TimeUs: 9_000_000))]
            : [new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000, Range: range))],
        Setup: "setup.place('beacon',[500000,0,0],[0,0,0]);setup.place('tackler',[1000,0,0],[0,0,0]);"
            + (disrupt ? "setup.lock('tackler','alpha');" : ""));

    private static void Advance(CombatReplaySession session, int tick)
    {
        while (session.Tick < tick) session.Step("step-" + session.Tick, session.Revision, budgetMs: 1);
    }
    private static ReplayEntity Alpha(ReplayFrame frame) => frame.Entities.Single(e => e.Id == "alpha");
    private static ReplayEvent[] Events(CombatReplaySession session) =>
        session.Frames(1, session.Tick).Frames.SelectMany(f => f.Events).ToArray();
    private static void Near(double expected, double actual) =>
        Assert.InRange(Math.Abs(expected - actual), 0, 1e-9 * Math.Max(1, Math.Abs(expected)));

    [Theory, InlineData("local-endpoint"), InlineData("low-capacitor"), InlineData("disruption-entry")]
    public void Timing_and_payment_match_actual_native_departure_samples(string suffix)
    {
        using var doc = Reference(suffix);
        var root = doc.RootElement;
        Assert.Equal("53ac75391ce1673a2fb591e676a351d10ef51c26",
            root.GetProperty("generator").GetProperty("version").GetString());
        var events = root.GetProperty("events").EnumerateArray().ToArray();
        var departure = events.Single(e => e.GetProperty("kind").GetString() == "SpatialDeparture");
        var travel = departure.GetProperty("trip").GetProperty("travel");
        var p = travel.GetProperty("parameters");
        var duration = WarpTravel.DurationUs(p.GetProperty("distanceMeters").GetDouble(),
            p.GetProperty("maximumWarpAuPerSecond").GetDouble(),
            p.GetProperty("maximumSubwarpMetersPerSecond").GetDouble());
        Assert.Equal(travel.GetProperty("timing").GetProperty("durationUs").GetInt64(), duration);
        var payment = events.Single(e => e.GetProperty("kind").GetString() == "WarpPaid").GetProperty("payment");
        Assert.True(payment.GetProperty("paid").GetBoolean()); // Includes actual low-capacitor paid+arrived.
        var budget = payment.GetProperty("budget"); var input = budget.GetProperty("input");
        Near(budget.GetProperty("requiredGJ").GetDouble(), WarpTravel.Cost(
            input.GetProperty("massKilograms").GetDouble(), input.GetProperty("needGJPerKgAu").GetDouble(),
            p.GetProperty("distanceMeters").GetDouble()));
    }

    [Fact]
    public async Task Public_travel_matches_native_snapshots_and_events_with_explicit_one_second_origin()
    {
        using var doc = Reference("local-endpoint");
        var session = CombatReplaySession.Open(Shared.Data, Input());
        try
        {
            Advance(session, 41);
            var expectedDeparture = doc.RootElement.GetProperty("events").EnumerateArray()
                .Single(e => e.GetProperty("kind").GetString() == "SpatialDeparture").GetProperty("timeUs").GetInt64();
            Assert.True(Events(session).Single(e => e.Kind == "warpDeparted").TimeUs == expectedDeparture + 1_000_000,
                string.Join("\n", Events(session).Select(e => JsonSerializer.Serialize(e))));
            foreach (var snapshot in doc.RootElement.GetProperty("snapshots").EnumerateArray())
            {
                var tick = (int)(snapshot.GetProperty("timeUs").GetInt64() / 1_000_000) + 1;
                var actual = Alpha(session.Frames(tick, tick).Frames.Single());
                var native = snapshot.GetProperty("ships").EnumerateArray()
                    .Single(s => s.GetProperty("id").GetString() == "alpha");
                for (var i = 0; i < 3; i++)
                {
                    var axis = new[] { "x", "y", "z" }[i];
                    Near(native.GetProperty("position").GetProperty(axis).GetDouble(), actual.Pos[i]);
                    Near(native.GetProperty("velocity").GetProperty(axis).GetDouble(), actual.Vel[i]);
                }
                Near(native.GetProperty("capacitor").GetDouble(), actual.Cap!.Value);
            }
            var nativeEvents = doc.RootElement.GetProperty("events").EnumerateArray().ToArray();
            var arrival = nativeEvents.Single(e => e.GetProperty("kind").GetString() == "SpatialArrival");
            Assert.Equal(arrival.GetProperty("timeUs").GetInt64() + 1_000_000,
                Events(session).Single(e => e.Kind == "warpArrived").TimeUs);
            Assert.Contains(session.Frames(1, 41).Frames, f => Alpha(f).State == "warping");
            Assert.Equal("stop", Alpha(session.Frames(41, 41).Frames.Single()).Nav!.Mode);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Disruption_waits_for_actual_cycle_end_not_the_old_native_immediate_stop_contract()
    {
        using var doc = Reference("disruption-entry");
        // Frozen capture observes immediate stop at8s and departure8.1s. Product cycle-lock is an
        // independent approved rule: requested stop9s after the shifted7s payment completes at12s.
        Assert.Equal(8_100_000, doc.RootElement.GetProperty("events").EnumerateArray()
            .Single(e => e.GetProperty("kind").GetString() == "SpatialDeparture").GetProperty("timeUs").GetInt64());
        var session = CombatReplaySession.Open(Shared.Data, Input(disrupt: true));
        try
        {
            Advance(session, 41);
            var events = Events(session);
            var end = events.Single(e => e.Kind == "effectEnded");
            Assert.Equal(12_000_000, end.TimeUs);
            var departure = events.Single(e => e.Kind == "warpDeparted");
            Assert.Equal(end.TimeUs + 100_000, departure.TimeUs);
            Assert.Equal("warpTo", Alpha(session.Frames(12, 12).Frames.Single()).Nav!.Mode);
            Assert.Single(events, e => e.Kind == "warpPaid");
            Assert.Single(events, e => e.Kind == "warpArrived");
            Assert.Equal(500000, Alpha(session.Frames(41, 41).Frames.Single()).Pos[0]);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Theory, InlineData(0), InlineData(10000)]
    public async Task Requested_offset_completes_and_can_be_replayed(double offset)
    {
        var session = CombatReplaySession.Open(Shared.Data, Input(offset));
        try
        {
            Advance(session, 30);
            var ship = Alpha(session.Frames(30, 30).Frames.Single());
            Assert.Equal(500000 - offset, ship.Pos[0]);
            Assert.All(ship.Vel, v => Assert.Equal(0, v));
            Assert.Single(Events(session), e => e.Kind == "warpPaid");
            Assert.Single(Events(session), e => e.Kind == "warpArrived");
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Preparation_can_be_replaced_but_transit_cannot_be_teleported_or_cancelled()
    {
        var input = Input() with { Commands = [.. Input().Commands!,
            new(2, "red", new("alpha", "stop", TimeUs: 2_000_000)),
            new(3, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 3_000_000)),
            new(8, "red", new("alpha", "stop", TimeUs: 8_000_000))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 30);
            using var native = Reference("cancel");
            var cancelledAt = native.RootElement.GetProperty("events").EnumerateArray()
                .Single(e => e.GetProperty("kind").GetString() == "WarpRequestCancelled")
                .GetProperty("timeUs").GetInt64();
            Assert.Equal(cancelledAt + 1_000_000, Events(session).Single(e => e.Kind == "warpCancelled").TimeUs);
            Assert.Single(Events(session), e => e.Kind == "warpArrived");
            Assert.Contains(Events(session), e => e.Kind == "commandRejected" && e.TimeUs >= 7_000_000);
            Assert.Equal(500000, Alpha(session.Frames(30, 30).Frames.Single()).Pos[0]);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Script_last_success_wins_duplicates_do_not_reset_and_warp_alias_stays_unsupported()
    {
        var script = """
            module.exports.loop=()=>{
              const a=Game.ships.A, b=Game.getObjectById('beacon');
              if(Game.time===0){ Memory.old=a.warp(b); Memory.bad=a.warpTo(b,-1); }
              if(a.state==='alive' && b){ a.approach(b); a.warpTo(b,10000); a.warpTo('invisible'); }
            };
            """;
        var input = Input(10000) with { Commands = null, Scripts = new Dictionary<string,
            IReadOnlyDictionary<string, string>> {
                ["red"] = new Dictionary<string, string> { ["main.js"] = script } } };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 30);
            Assert.Single(Events(session), e => e.Kind == "warpRequested");
            Assert.Equal(490000, Alpha(session.Frames(30, 30).Frames.Single()).Pos[0]);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Invalid_hidden_and_unaffordable_routes_fail_without_payment_or_replacing_a_valid_intent()
    {
        var input = Input() with { Commands = [
            new(1, "red", new("alpha", "warpTo", Target: "tackler", TimeUs: 1_000_000)),
            new(2, "red", new("alpha", "warpTo", Target: "missing")),
            new(3, "red", new("alpha", "warpTo", Target: "beacon", Range: -1)),
            new(4, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 4_000_000))],
            Setup = "setup.place('beacon',[100000000000000,0,0],[0,0,0]);"
                + "setup.place('tackler',[1000,0,0],[0,0,0]);" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 30);
            var events = Events(session);
            Assert.Equal(3, events.Count(e => e.Kind == "commandRejected"));
            using var native = Reference("admission");
            var shortRoute = native.RootElement.GetProperty("events").EnumerateArray()
                .Single(e => e.GetProperty("timeUs").GetInt64() == 1_000_000).GetProperty("reason").GetString();
            Assert.Equal(shortRoute, events.First(e => e.Kind == "commandRejected").Details["reason"]);
            Assert.Single(events, e => e.Kind == "warpFailed"
                && Equals(e.Details["reason"], "INSUFFICIENT_CAPACITOR"));
            Assert.DoesNotContain(events, e => e.Kind is "warpPaid" or "warpDeparted" or "warpArrived");
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Hidden_destination_is_indistinguishable_from_missing()
    {
        var input = Input() with { Commands = [new(1, "red", new("alpha", "warpTo", Target: "tackler")),
            new(2, "red", new("alpha", "warpTo", Target: "missing"))], Grids = [
            new("home", new(-100, -100, -100), new(100, 100, 100)),
            new("away", new(900, -100, -100), new(1100, 100, 100))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 3);
            var failures = Events(session).Where(e => e.Kind == "commandRejected").ToArray();
            Assert.Equal(2, failures.Length);
            Assert.Equal(failures[0].Details["reason"], failures[1].Details["reason"]);
            Assert.DoesNotContain(Events(session), e => e.Kind == "warpRequested");
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Destination_departing_during_preparation_fails_without_payment_and_replays()
    {
        var input = Input() with { Commands = [.. Input().Commands!,
            new(1, "blue", new("beacon", "warpTo", Target: "alpha", TimeUs: 1_000_000))],
            Ships = Input().Ships.Select(s => s.Id == "beacon" ? s with { Team = "blue" } : s).ToArray(),
            Setup = "setup.place('beacon',[500000,0,0],[-456.25,0,0]);" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 2);
            using var observed = JsonDocument.Parse(ReplayJson.Bytes(session.Observe("red")));
            var failure = observed.RootElement.GetProperty("observation").GetProperty("events").EnumerateArray()
                .Single(e => e.GetProperty("kind").GetString() == "warpFailed");
            Assert.Equal(-7, failure.GetProperty("code").GetInt32());
            Assert.Equal(JsonValueKind.Null, failure.GetProperty("targetId").ValueKind);
            Advance(session, 30);
            Assert.Single(Events(session), e => e.SourceId == "alpha" && e.Kind == "warpFailed"
                && Equals(e.Details["reason"], "TARGET_UNAVAILABLE"));
            Assert.DoesNotContain(Events(session), e => e.SourceId == "alpha" && e.Kind == "warpPaid");
            Assert.Equal("stop", Alpha(session.Frames(30, 30).Frames.Single()).Nav!.Mode);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Recalled_drones_do_not_permanently_block_later_warp()
    {
        var input = Input() with { Ships = [Input().Ships[0] with {
            Fit = CombatReplaySessionTests.Fit("[Vexor, drones]\n\n\n\nHobgoblin II x1\n") },
            Input().Ships[1], Input().Ships[2]],
            Commands = [new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000)),
                new(2, "red", new("alpha", "deactivate", "drone:0", TimeUs: 1_000_001)),
                new(5, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 5_000_000))],
            Setup = Input().Setup + "setup.lock('alpha','tackler');setup.setDroneState('alpha','drone:0',1);"
                + "setup.setDroneTarget('alpha','drone:0','tackler');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 41);
            var events = Events(session);
            Assert.Contains(events, e => e.Kind == "commandRejected"
                && Equals(e.Details["reason"], "UNSUPPORTED_MECHANISM"));
            Assert.Single(events, e => e.Kind == "warpRequested" && e.TimeUs == 5_000_000);
            Assert.Single(events, e => e.Kind == "warpArrived");
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Departure_releases_incoming_and_outgoing_completed_or_pending_locks(bool completed)
    {
        var input = Input() with { Setup = Input().Setup + (completed
                ? "setup.lock('alpha','tackler');setup.lock('tackler','alpha');" : ""),
            Commands = [.. Input().Commands!,
                .. completed ? Array.Empty<ScenarioCommand>() : [
                    new(4, "red", new("alpha", "lock", Target: "tackler", TimeUs: 3_900_000)),
                    new(4, "blue", new("tackler", "lock", Target: "alpha", TimeUs: 3_900_000))]] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 5);
            foreach (var ship in session.Frames(5, 5).Frames.Single().Entities)
                Assert.Empty(ship.Locks!);
            Assert.Equal(2, Events(session).Count(e => e.Kind == "lockLost" && e.TimeUs == 4_200_000));
            Assert.Contains(Events(session), e => e.Kind == "lockLost" && e.SourceId == "alpha"
                && Equals(e.Details["reason"], "SOURCE_UNAVAILABLE"));
            Assert.Contains(Events(session), e => e.Kind == "lockLost" && e.SourceId == "tackler"
                && Equals(e.Details["reason"], "TARGET_UNAVAILABLE"));
            Advance(session, 30);
            Assert.DoesNotContain(Events(session), e => e.Kind == "lockCompleted");
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Timed_dock_cannot_cross_departure_after_boundary_admission()
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, station]\n\n\n200mm AutoCannon II, EMP S\n");
        var input = Input() with { Ships = [new("alpha", "red", "A", fit),
            new("beacon", "red", "B", fit)], Stations = [new("station", 5_000_000, 185)],
            Commands = [new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000)),
                new(5, "red", new("alpha", "dock", Target: "station", TimeUs: 4_500_000))],
            Setup = "setup.place('beacon',[500000,0,0],[0,0,0]);" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 30);
            var events = Events(session);
            Assert.Contains(events, e => e.Kind == "warpDeparted" && e.TimeUs < 4_500_000);
            Assert.Contains(events, e => e.Kind == "commandRejected" && e.TimeUs == 4_500_000
                && Equals(e.Details["reason"], "ENTITY_NOT_IN_SPACE"));
            Assert.DoesNotContain(events, e => e.Kind == "docked");
            Assert.Single(events, e => e.Kind == "warpArrived");
            Assert.Equal("alive", Alpha(session.Frames(30, 30).Frames.Single()).State);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Transit_remains_visible_to_owner_but_not_other_owners_until_arrival()
    {
        var session = CombatReplaySession.Open(Shared.Data, Input());
        try
        {
            Advance(session, 8);
            using var red = JsonDocument.Parse(ReplayJson.Bytes(session.Observe("red")));
            using var blue = JsonDocument.Parse(ReplayJson.Bytes(session.Observe("blue")));
            var owned = red.RootElement.GetProperty("observation").GetProperty("ships").EnumerateArray();
            Assert.Equal("warping", owned.Single(s => s.GetProperty("id").GetString() == "alpha")
                .GetProperty("state").GetString());
            Assert.DoesNotContain(blue.RootElement.GetProperty("observation").GetProperty("ships").EnumerateArray(),
                s => s.GetProperty("id").GetString() == "alpha");
            Advance(session, 30);
            using var arrived = JsonDocument.Parse(ReplayJson.Bytes(session.Observe("blue")));
            Assert.Contains(arrived.RootElement.GetProperty("observation").GetProperty("ships").EnumerateArray(),
                s => s.GetProperty("id").GetString() == "alpha");
        }
        finally { await session.CloseAsync(); }
    }
}
