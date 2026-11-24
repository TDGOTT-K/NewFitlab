using System.Text.Json;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Space;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class FittedMicroJumpTests
{
    private const string Case = "combat-fitted-micro-jump.json";
    private const long Second = 1_000_000;
    private static JsonElement Read(string directory) => JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(
        Path.Combine(ScenarioStdioClient.Root, directory, Case)));
    private static ReplayEntity Pilot(ReplayFrame frame) => frame.Entities.Single(e => e.Id == "pilot");
    private static double? Signature(CombatReplaySession session, ReplayEntity pilot) =>
        pilot.Cur.GetValueOrDefault("signatureRadius")
        ?? session.Manifest.Entities.Single(e => e.Id == "pilot").Base["signatureRadius"];
    private static ScenarioCommand Activate(long at) => new((int)((at + Second - 1) / Second),
        "pilot", new("pilot", "activate", "med:0", TimeUs: at));
    private static ScenarioCommand Tackle(long at, bool start) => new((int)(at / Second), "tackle",
        new("tackle", start ? "activate" : "deactivate", "med:0", start ? "pilot" : null, at));

    private static ScenarioInput Input(JsonElement config, string type, params ScenarioCommand[] commands) =>
        new(config.GetProperty("seed").GetUInt64(), 12, [new("pilot", "Pilot", "#ff0000"),
            new("tackle", "Tackle", "#0000ff")],
            [new("pilot", "pilot", "Pilot", CombatReplaySessionTests.Fit(config.GetProperty("pilotEft").GetString()!)),
             new("tackle", "tackle", "Tackle", CombatReplaySessionTests.Fit(
                 config.GetProperty("tackleEft").GetProperty(type).GetString()!))], commands,
            Setup: $"setup.place('tackle',[{config.GetProperty("tackleX").GetInt32()},0,0],[0,0,0]);"
                + "setup.lock('tackle','pilot');");

    [Theory]
    [InlineData("disruptor")]
    [InlineData("scrambler")]
    public async Task Applicable_fitted_lifecycle_matches_frozen_capture(string type)
    {
        var config = Read("cases/combat/commands");
        var evidence = Read("cases/ref/legacy/combat-raw");
        Assert.True(JsonElement.DeepEquals(config, evidence.GetProperty("config")));
        Assert.Equal("53ac75391ce1673a2fb591e676a351d10ef51c26",
            evidence.GetProperty("generator").GetProperty("version").GetString());
        var capture = evidence.GetProperty("controls").GetProperty(type).GetProperty("capture");
        var input = Input(config, type, Tackle(config.GetProperty("tackleAtUs").GetInt64(), true),
            Activate(config.GetProperty("activateAtUs").GetInt64()));
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            session.Step("all", 0, input.DurationSeconds, 30_000);
            foreach (var row in capture.GetProperty("observations").EnumerateArray())
            {
                var tick = (int)(row.GetProperty("timeUs").GetInt64() / Second);
                var pilot = Pilot(session.Frames(tick, tick).Frames.Single());
                var pos = row.GetProperty("position");
                Assert.Equal(new[] { pos.GetProperty("x").GetDouble(), pos.GetProperty("y").GetDouble(),
                    pos.GetProperty("z").GetDouble() }, pilot.Pos);
                Assert.Equal(row.GetProperty("signature").GetDouble(), Signature(session, pilot));
                Assert.Equal(row.GetProperty("active").GetBoolean(), pilot.Modules.Single().Cycling);
                Assert.Equal(row.GetProperty("capacitor").GetDouble(), pilot.Cap!.Value, 7);
            }
            var events = session.Frames(1, input.DurationSeconds).Frames.SelectMany(f => f.Events).ToArray();
            var payment = capture.GetProperty("events").EnumerateArray().Where(e =>
                e.GetProperty("kind").GetString() == "Activated"
                && e.GetProperty("sourceId").GetString() == "pilot").ToArray();
            var actualPaid = events.Where(e => e.SourceId == "pilot" && e.Kind == "activated").ToArray();
            Assert.Equal(payment.Select(e => e.GetProperty("timeUs").GetInt64()), actualPaid.Select(e => e.TimeUs));
            if (type == "scrambler") Assert.Contains(events, e => e is { SourceId: "pilot", Kind: "commandRejected" }
                && Equals(e.Details["reason"], "MICROJUMP_INHIBITED"));
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    public async Task Paid_spool_uses_completion_scramble_and_ignores_early_deactivation(
        bool scramble, bool clear, bool stop)
    {
        var config = Read("cases/combat/commands");
        const int readyTick = 190;
        const long ready = readyTick * Second;
        var commands = new List<ScenarioCommand> { Activate(Second), Activate(ready - 1), Activate(ready) };
        if (scramble) commands.Add(Tackle(3 * Second, true));
        if (scramble) commands.Add(Tackle((clear ? 4 : 11) * Second, false));
        if (stop) commands.Add(new(3, "pilot", new("pilot", "deactivate", "med:0", TimeUs: 3 * Second)));
        var input = Input(config, "scrambler", commands.OrderBy(c => c.Tick).ToArray())
            with { DurationSeconds = readyTick };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var frames = session.Step("all", 0, readyTick, 30_000).Frames;
            ReplayEntity At(int tick) => Pilot(frames.Single(f => f.Tick == tick));
            Assert.Equal(0, At(9).Pos[0]);
            Assert.True(At(9).Modules.Single().Cycling);
            Assert.Equal(Signature(session, At(10)) * 2.5, Signature(session, At(9)));
            Assert.Equal(scramble && !clear ? 0 : 100_000, At(10).Pos[0]);
            Assert.False(At(10).Modules.Single().Cycling);
            var payments = frames.SelectMany(f => f.Events)
                .Where(e => e is { SourceId: "pilot", Kind: "activated" });
            Assert.Equal(new[] { Second, ready }, payments.Select(e => e.TimeUs));
            Assert.Contains(frames.Single(f => f.Tick == readyTick).Events, e => e.Kind == "commandRejected"
                && e.TimeUs == ready - 1 && Equals(e.Details["reason"], "REACTIVATION_DELAY"));
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public void Pending_spool_snapshot_restores_heading_velocity_and_cooldown()
    {
        const long due = 10 * Second;
        var input = Input(Read("cases/combat/commands"), "disruptor", Activate(Second));
        input = input with { Setup = input.Setup + "setup.place('pilot',[0,0,0],[0,-50,0]);" };
        var setup = ScenarioAdmission.Compile(Shared.Data, new(Shared.Data), input,
            new ScenarioBuilder(input).State, null);
        var actual = new ReplayWorld(setup);
        var control = new ReplayWorld(setup);
        actual.Submit(new(0, "pilot", "input", 0, input.Commands!.Single().Command));
        actual.World.AdvanceTo(Second);
        actual.AdvanceTo(due - 1);
        control.AdvanceTo(due - 1);
        var ship = setup.Combat.Definition.Ship(0);
        SpaceRow Body(ReplayWorld world) => world.Kernel.Api<SpaceApi>(EveModules.Id(EveModule.Space)).Read(ship);
        Assert.Equal(Body(control), Body(actual));
        var saved = actual.Kernel.Capture();
        actual.AdvanceTo(due);
        control.AdvanceTo(due);
        var baseline = Body(control);
        Assert.Equal(baseline with { Position = baseline.Position + new Vec3(0, -100_000, 0) }, Body(actual));
        var drive = actual.Kernel.Api<MicroJumpApi>(EveModules.Id(EveModule.Space))
            .Read(setup.Combat.Definition.Module(0));
        Assert.Equal(190 * Second, drive.ReadyAtUs);
        var hash = actual.StateHash();
        actual.Kernel.Restore(saved);
        actual.AdvanceTo(due);
        Assert.Equal(hash, actual.StateHash());
    }

    [Fact]
    public async Task Delayed_pulse_samples_the_fitted_jump_destination_at_the_shared_deadline()
    {
        const long due = 10 * Second;
        var pulse = new ReplayCommand("tackle", "radialPulseAfter", TimeUs: Second)
            { RadialPulseAfter = new(new(100_000, 0, 0), due - Second, 100, 50) };
        var input = Input(Read("cases/combat/commands"), "disruptor", Activate(Second), new(1, "tackle", pulse));
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var frames = session.Step("all", 0, input.DurationSeconds, 30_000).Frames;
            var hit = Assert.Single(frames.SelectMany(f => f.Events), e => e.Kind == "radialPulseHit");
            Assert.Equal("pilot", hit.TargetId);
            Assert.Equal(due, hit.TimeUs);
            Assert.Equal(100_000, Pilot(frames.Single(f => f.Tick == 10)).Pos[0]);
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Script_activates_the_fitted_slot_through_verified_replay()
    {
        var input = Input(Read("cases/combat/commands"), "disruptor") with
        {
            Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["pilot"] = new Dictionary<string, string>
                {
                    ["main.js"] = "module.exports.loop=()=>{if(!Memory.started){"
                        + "if(Game.ships.Pilot.activate('M1')===OK)Memory.started=true;}};",
                },
            },
        };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var frames = session.Step("all", 0, 12, 30_000).Frames;
            Assert.Single(frames.SelectMany(f => f.Events), e => e is { Kind: "activated", Module: "med:0" });
            Assert.Equal(100_000, Pilot(frames.Last()).Pos[0]);
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
