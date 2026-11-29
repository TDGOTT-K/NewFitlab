using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Admission;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class RadialPulseTests
{
    private const long At = 500_000;
    private static ReplayCommand Pulse => new("source", "radialPulse", TimeUs: At)
        { RadialPulse = new(1000, 50) };
    private const long Due = 2_500_000;
    private static ReplayCommand DelayedPulse => new("source", "radialPulseAfter", TimeUs: At)
        { RadialPulseAfter = new(new(1000, 200, -300), Due - At, 100, 50) };

    private static ScenarioInput Input(params ScenarioCommand[] commands)
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, sandbox]\n");
        return new(1002, 2, [new("red", "Red", "#f00"), new("blue", "Blue", "#00f")],
            [new("source", "red", "Source", fit), new("inside", "blue", "Inside", fit),
                new("outside", "blue", "Outside", fit), new("edge", "red", "Edge", fit)], commands,
            Setup: """
                setup.place('source',[0,0,0],[200,0,0]);
                setup.place('edge',[0,0,1000],[200,0,0]);
                setup.place('inside',[1010,0,0],[0,0,0]);
                setup.place('outside',[-999,0,0],[0,0,0]);
                """);
    }

    [Theory]
    [InlineData(null, "th", 40)]
    [InlineData("thermal", "th", 40)]
    [InlineData("em", "em", 50)]
    [InlineData("explosive", "ex", 25)]
    [InlineData("kinetic", "ki", 30)]
    public async Task Samples_moving_source_and_replays_inclusive_hits_in_the_selected_channel(
        string? selector, string key, double shieldLoss)
    {
        var payload = JsonSerializer.SerializeToNode(Pulse, FitEvalContract.Json)!;
        if (selector is not null) payload["radialPulse"]!["damageChannel"] = selector;
        var pulse = payload.Deserialize<ReplayCommand>(FitEvalContract.Json)!;
        var replay = await RunPulse(pulse, selector == "thermal" ? null : selector, key, shieldLoss);
        if (selector == "thermal") Assert.Equal(await RunPulse(Pulse, null, key, shieldLoss), replay);
    }

    private static async Task<byte[]> RunPulse(ReplayCommand pulse, string? wireChannel, string key, double shieldLoss)
    {
        var session = CombatReplaySession.Open(Shared.Data, Input(new ScenarioCommand(1, "red", pulse)));
        try
        {
            Assert.True(session.Apply("manual", 0, "red", [pulse]).Accepted);
            var frames = session.Step("step", session.Revision, 2, 30_000).Frames;
            var hits = frames[0].Events.Where(e => e.Kind == "radialPulseHit").ToArray();
            Assert.Equal(new[] { "edge", "inside" }, hits.Select(e => e.TargetId));
            Assert.All(hits, hit =>
            {
                AssertHit(hit, null, At, shieldLoss, key);
                var applied = JsonSerializer.SerializeToElement(hit.Details["applied"]);
                Assert.Equal(0, applied.GetProperty("armor").GetDouble());
                Assert.Equal(0, applied.GetProperty("hull").GetDouble());
            });
            Assert.Equal(0L, Assert.Single(frames[0].Events, e => e.Kind == "commandApplied").Details["commandSeq"]);
            Assert.Equal("UNSUPPORTED_MECHANISM",
                Assert.Single(frames[0].Events, e => e.Kind == "commandRejected").Details["reason"]);
            Assert.DoesNotContain(frames[1].Events, e => e.Kind == "radialPulseHit");
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
            var lines = file.Read();
            var recorded = lines[2]["record"]!["commands"]![0]!["command"]!["radialPulse"]!;
            Assert.Equal(wireChannel, (string?)recorded["damageChannel"]);
            var canonical = ReplayJson.Bytes(lines);
            recorded["thermalDamage"] = 51;
            file.Write(lines);
            Assert.Equal("record.commands", ReplayVerifier.Verify(Shared.Data, file.Path).Path);
            return canonical;
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Two_due_pulses_fit_alongside_a_full_immediate_pulse_batch()
    {
        const int limit = CombatAdmission.ReplayCommandSeedLimit;
        var pulse = Pulse with { TimeUs = Due, RadialPulse = new(10_000, 1) };
        var delayed = DelayedPulse with { RadialPulseAfter = new(new(0, 0, 0), Due - At, 10_000, 1) };
        var commands = Enumerable.Repeat(new ScenarioCommand(3, "red", pulse), limit + 1);
        var input = Input([new(1, "red", delayed), new(1, "red", delayed), .. commands]) with { DurationSeconds = 3 };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var events = session.Step("step", 0, 3, 30_000).Frames[2].Events;
            var hits = events.Where(e => e.Kind == "radialPulseHit").ToArray();
            Assert.Equal(limit * 3 + 2 * 4, hits.Length);
            Assert.All(hits.Take(4), hit => Assert.Equal(0L, hit.Details["commandSeq"]));
            Assert.All(hits.Skip(4).Take(4), hit => Assert.Equal(1L, hit.Details["commandSeq"]));
            Assert.Equal("COMMAND_LIMIT",
                Assert.Single(events, e => e.Kind == "commandRejected").Details["reason"]);
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(double.PositiveInfinity, 50)]
    [InlineData(1000, -1)]
    [InlineData(1000, double.NaN)]
    [InlineData(1000, 50, (PulseDamageChannel)4)]
    public void Rejects_invalid_authored_payload(double radius, double damage,
        PulseDamageChannel channel = PulseDamageChannel.Thermal)
    {
        var command = Pulse with { RadialPulse = new(radius, damage) { DamageChannel = channel } };
        var input = Input(new ScenarioCommand(1, "red", command));
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("commands/0/command/radialPulse", fault.Path);
    }

    [Fact]
    public async Task Destroyed_ships_cannot_emit_or_receive_later_pulses()
    {
        var lethal = Pulse with { RadialPulse = new(1000, 10_000) };
        var deadSource = Pulse with { Ship = "inside", TimeUs = At + 1 };
        var followUp = Pulse with { TimeUs = At + 2, RadialPulse = new(10_000, 1) };
        var session = CombatReplaySession.Open(Shared.Data,
            Input(new(1, "red", lethal), new(1, "blue", deadSource), new(1, "red", followUp)));
        try
        {
            var events = Assert.Single(session.Step("step", 0).Frames).Events;
            var rejected = Assert.Single(events, e => e.Kind == "commandRejected");
            Assert.Equal("ENTITY_NOT_IN_SPACE", rejected.Details["reason"]);
            Assert.Equal("inside", rejected.SourceId);
            var hit = Assert.Single(events, e => e.Kind == "radialPulseHit" && e.TimeUs == At + 2);
            Assert.Equal("outside", hit.TargetId);
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fixed_point_pulse_samples_due_positions_after_displacement_and_replays(bool report)
    {
        var payload = JsonSerializer.SerializeToNode(DelayedPulse, FitEvalContract.Json)!;
        payload["radialPulseAfter"]!["reportResolution"] = report;
        var pulse = payload.Deserialize<ReplayCommand>(FitEvalContract.Json)!;
        if (!report) Assert.Equal(ReplayJson.Bytes(DelayedPulse), ReplayJson.Bytes(pulse));
        var miss = pulse with { Ship = "edge", RadialPulseAfter = pulse.RadialPulseAfter!.Value with
            { Center = new(10_000, 0, 0) } };
        var move = new ReplayCommand("inside", "displaceAfter", TimeUs: At)
            { Displacement = new(new(-101, 0, 0), Due - At) };
        var input = Input(report ? [new(1, "red", pulse), new(1, "blue", move), new(1, "red", miss)]
            : [new(1, "red", pulse), new(1, "blue", move)]) with
        {
            DurationSeconds = 4,
            Setup = """
                setup.place('source',[1100,200,-300],[0,0,0]);
                setup.place('edge',[900,200,-300],[0,0,0]);
                setup.place('inside',[1101,200,-300],[0,0,0]);
                setup.place('outside',[1000,200,-300],[200,0,0]);
                """,
        };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Assert.True(session.Apply("manual", 0, "red", [pulse]).Accepted);
            var pending = session.Step("pending", session.Revision, 2, 30_000).Frames;
            Assert.Single(pending[0].Events,
                e => e.Kind == "commandApplied" && e.SourceId == "source" && e.TimeUs == At);
            Assert.Equal("UNSUPPORTED_MECHANISM",
                Assert.Single(pending[0].Events, e => e.Kind == "commandRejected").Details["reason"]);
            Assert.All(pending, frame =>
            {
                Assert.DoesNotContain(frame.Events, e => e.Kind is "radialPulseHit" or "radialPulseResolved");
                Assert.Equal(session.InitialFrame.Entities.Select(e => e.Hp![0]), frame.Entities.Select(e => e.Hp![0]));
            });
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
            var recorded = file.Read()[2]["record"]!["commands"]![1]!["command"]!["radialPulseAfter"]!;
            Assert.Equal(report ? true : (bool?)null, (bool?)recorded["reportResolution"]);
            var frames = session.Step("due", session.Revision, 2, 30_000).Frames;
            var hits = frames[0].Events.Where(e => e.Kind == "radialPulseHit").ToArray();
            Assert.Equal(new[] { "edge", "inside", "source" }, hits.Select(e => e.TargetId));
            Assert.All(hits, hit =>
            {
                Assert.Equal("source", hit.SourceId);
                Assert.Equal(Due, hit.TimeUs);
                var applied = JsonSerializer.SerializeToElement(hit.Details["applied"]);
                Assert.Equal(40, applied.GetProperty("shield").GetDouble());
            });
            Assert.DoesNotContain(frames[1].Events, e => e.Kind is "radialPulseHit" or "radialPulseResolved");
            session.Export(file.Path);
            file.Verify();
            var wireEvents = file.Read()[4]["frame"]!["events"]!.AsArray()
                .Where(e => (string?)e!["kind"] == "radialPulseResolved");
            string[] authors = report ? ["source", "edge"] : [];
            Assert.Equal(ReplayJson.Bytes(authors.Select((sourceId, i) => new
            {
                seq = hits[^1].Seq + 1 + i, timeUs = Due, kind = "radialPulseResolved",
                sourceId, targetId = (string?)null, module = (string?)null, commandSeq = 1L + i,
            })), ReplayJson.Bytes(wireEvents));
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(0L, PulseDamageChannel.Em, "em", "em", 50)]
    [InlineData(0L, PulseDamageChannel.Explosive, "explosive", "ex", 25)]
    [InlineData(0L, PulseDamageChannel.Kinetic, "kinetic", "ki", 30)]
    [InlineData(1_000_000L, PulseDamageChannel.Thermal, null, "th", 40)]
    public async Task Two_fixed_centers_keep_independent_due_times_and_hit_attribution(long laterUs,
        PulseDamageChannel channel, string? wireChannel, string damageKey, double applied)
    {
        var first = DelayedPulse with { RadialPulseAfter = new(new(600, 0, 0), Due - At, 600, 50) };
        var second = DelayedPulse with
        {
            RadialPulseAfter = new(new(1010, 0, 0), Due - At + laterUs, 100, 50) { DamageChannel = channel },
        };
        var input = Input(new(1, "red", first), new(1, "red", second)) with { DurationSeconds = 4 };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var pending = session.Step("pending", 0, 2, 30_000).Frames.SelectMany(f => f.Events).ToArray();
            Assert.Equal(new object?[] { 0L, 1L }, pending.Where(e => e.Kind == "commandApplied")
                .Select(e => e.Details["commandSeq"]));
            Assert.DoesNotContain(pending, e => e.Kind == "radialPulseHit");
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
            var recorded = file.Read()[2]["record"]!["commands"]!;
            Assert.Null(recorded[0]!["command"]!["radialPulseAfter"]!["damageChannel"]);
            Assert.Equal(wireChannel, (string?)recorded[1]!["command"]!["radialPulseAfter"]!["damageChannel"]);
            var hits = session.Step("due", session.Revision, 2, 30_000).Frames.SelectMany(f => f.Events)
                .Where(e => e.Kind == "radialPulseHit").ToArray();
            Assert.Equal(new[] { "inside", "source", "inside" }, hits.Select(e => e.TargetId));
            Assert.All(hits.Take(2), hit => AssertHit(hit, 0L, Due, 40));
            AssertHit(hits[2], 1L, Due + laterUs, applied, damageKey);
            session.Export(file.Path);
            file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stationary_diagonal_hits_at_exact_radius_only(bool delayed)
    {
        var s = Math.ScaleB(1, 500);
        ReplayCommand Fire(double r, long t) => delayed
            ? DelayedPulse with { TimeUs = t, RadialPulseAfter = new(Vec3.Zero, Due - At, r, 1) }
            : Pulse with { TimeUs = t, RadialPulse = new(r, 1) };
        var input = Input(new(1, "red", Fire(Math.BitDecrement(33 * s), At)), new(1, "red", Fire(33 * s, At + 1)));
        var setup = FormattableString.Invariant($"setup.place('edge',[{17 * s},{20 * s},{20 * s}],[0,0,0]);");
        var session = CombatReplaySession.Open(Shared.Data, input with { DurationSeconds = 3, Setup = setup });
        try
        {
            var events = session.Step("step", 0, 3, 30_000).Frames.SelectMany(f => f.Events).ToArray();
            Assert.Equal(2, events.Count(e => e.Kind == "commandApplied"));
            Assert.Equal((delayed ? Due : At) + 1,
                Assert.Single(events, e => e.Kind == "radialPulseHit" && e.TargetId == "edge").TimeUs);
        }
        finally { await session.CloseAsync(); }
    }

    private static void AssertHit(ReplayEvent hit, long? commandSeq, long timeUs, double shieldLoss, string key = "th")
    {
        Assert.Equal("source", hit.SourceId);
        Assert.Equal(commandSeq, hit.Details.TryGetValue("commandSeq", out var seq) ? seq : null);
        Assert.Equal(timeUs, hit.TimeUs);
        var damage = JsonSerializer.SerializeToElement(hit.Details["damage"]);
        foreach (var name in new[] { "em", "ex", "ki", "th" })
            Assert.Equal(name == key ? 50 : 0, damage.GetProperty(name).GetDouble());
        Assert.Equal(shieldLoss, JsonSerializer.SerializeToElement(hit.Details["applied"])
            .GetProperty("shield").GetDouble(), 9);
    }

    [Theory]
    [InlineData("\"unknown\"")]
    [InlineData("\"EM\"")]
    [InlineData("1")]
    [InlineData("null")]
    [InlineData("[\"em\",\"thermal\"]")]
    public void Rejects_invalid_damage_channel_json(string selector)
    {
        foreach (var pulse in new[] { Pulse, DelayedPulse })
        {
            var input = JsonNode.Parse(ReplayJson.Bytes(Input(new ScenarioCommand(1, "red", pulse))))!;
            input["commands"]![0]!["command"]![pulse.Action]!["damageChannel"] = JsonNode.Parse(selector);
            var fault = Assert.Throws<JsonException>(() => input.Deserialize<ScenarioInput>(FitEvalContract.Json));
            Assert.Equal($"$.commands[0].command.{pulse.Action}.damageChannel", fault.Path);
        }
    }

    [Fact]
    public void Rejects_third_delayed_pulse_even_on_another_tick()
    {
        var input = Input(new(1, "red", DelayedPulse), new(1, "red", DelayedPulse), new(2, "red", DelayedPulse));
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("commands/2/command/radialPulseAfter", fault.Path);
    }

    [Theory]
    [InlineData(0, 0, PulseDamageChannel.Thermal)]
    [InlineData(0, -1, PulseDamageChannel.Thermal)]
    [InlineData(double.NaN, 1, PulseDamageChannel.Thermal)]
    [InlineData(0, 1, (PulseDamageChannel)4)]
    public void Rejects_invalid_delayed_pulse(double x, long delayUs, PulseDamageChannel channel)
    {
        var request = new DelayedRadialPulseRequest(new(x, 200, -300), delayUs, 100, 50) { DamageChannel = channel };
        var input = Input(new ScenarioCommand(1, "red", DelayedPulse with { RadialPulseAfter = request }));
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("commands/0/command/radialPulseAfter", fault.Path);
    }
}
