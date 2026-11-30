using System.Text.Json;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class FittedSmartbombTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task One_fitted_pulse_pays_once_and_hits_hulls_at_or_inside_range(bool script)
    {
        var path = Path.Combine(ScenarioStdioClient.Root, "cases/combat/commands/combat-fitted-smartbomb.json");
        using var data = JsonDocument.Parse(File.ReadAllText(path));
        var config = data.RootElement;
        var pilot = CombatReplaySessionTests.Fit(config.GetProperty("pilotEft").GetString()!);
        var receiver = CombatReplaySessionTests.Fit(config.GetProperty("receiverEft").GetString()!);
        var time = config.GetProperty("activateAtUs").GetInt64();
        var input = new ScenarioInput(config.GetProperty("seed").GetUInt64(), 3,
            [new("red", "Red", "#ff0000"), new("blue", "Blue", "#0000ff")],
            [new("pilot", "red", "Pilot", pilot), new("inside", "red", "Inside", receiver),
                new("edge", "blue", "Edge", receiver), new("outside", "blue", "Outside", receiver)],
            script ? [] : [new(2, "red", new("pilot", "activate", "high:0", TimeUs: time))],
            Setup: string.Concat(config.GetProperty("positions").EnumerateObject().Select(p =>
                $"setup.place('{p.Name}',[{p.Value.GetRawText()},0,0],[0,0,0]);")));
        if (script)
            input = input with { Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["red"] = new Dictionary<string, string>
                { ["main.js"] = "module.exports.loop=()=>{if(Game.time===1)Game.ships.Pilot.activate('H1');};" },
            } };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var frames = session.Step("all", 0, input.DurationSeconds, 30_000).Frames;
            var activation = Assert.Single(frames.SelectMany(f => f.Events),
                e => e is { Kind: "activated", SourceId: "pilot", Module: "high:0" });
            if (!script) Assert.Equal(time, activation.TimeUs);
            var hitFrame = frames.Single(f => f.Events.Contains(activation));
            ReplayEntity At(string id) => hitFrame.Entities.Single(e => e.Id == id);
            ReplayEntity Before(string id) => session.InitialFrame.Entities.Single(e => e.Id == id);
            var spent = Before("pilot").Cap!.Value - At("pilot").Cap!.Value;
            if (script) Assert.InRange(spent, 29, 30);
            else Assert.Equal(30, spent, 9);
            Assert.Equal(Before("pilot").Hp![0], At("pilot").Hp![0]);
            Assert.Equal(Before("outside").Hp![0], At("outside").Hp![0]);
            Assert.InRange(Before("inside").Hp![0] - At("inside").Hp![0], 49, 50);
            Assert.Equal(At("inside").Hp![0], At("edge").Hp![0]);
            Assert.True(At("pilot").Modules.Single().Cycling);
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
