using NEngine.Host.CombatReplay;
using System.Text;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ReplaySizeTests(ITestOutputHelper output)
{
    [Fact]
    public void Hundred_ship_C1_C8_mixed_workload_meets_frame_and_gzip_targets_for_300_seconds()
    {
        // Five pairs per mechanism plus twenty recharge controls: 100 ships, no scripts.
        string[] fits =
        [
            "[Rifter, C1 recharge]\n",
            "[Rifter, C2 turret]\n\n\n200mm AutoCannon II, EMP S\n",
            "[Kestrel, C3 missile]\n\n\nLight Missile Launcher I, Scourge Light Missile\n",
            "[Vexor, C4 drone]\n\n\n\nHobgoblin II x1\n",
            "[Rifter, C5 energy]\n\n\nSmall Energy Neutralizer II\n",
            "[Rifter, C6 repair]\nSmall Armor Repairer II\n",
            "[Rifter, C7 web]\n\nStasis Webifier II\n",
            "[Rifter, C8 logistics]\n\n\nSmall Remote Shield Booster II\n",
        ];
        var ships = new List<ScenarioShip>();
        var setup = new StringBuilder();
        var controls = CombatReplaySessionTests.Fit(fits[0]);
        for (var mechanism = 0; mechanism < fits.Length; mechanism++)
        {
            var fit = CombatReplaySessionTests.Fit(fits[mechanism]);
            for (var pair = 0; pair < 5; pair++)
            {
                var id = "m" + mechanism + "p" + pair;
                ships.Add(new(id, "red", id, fit));
                ships.Add(new(id + "t", mechanism == 7 ? "red" : "blue", id + "t", controls));
                setup.Append($"setup.place('{id}', [{pair * 10},0,0], [0,0,0]);");
                setup.Append($"setup.place('{id}t', [{1000 + pair * 10},0,0], [0,0,0]);");
                setup.Append($"setup.setFractions('{id}', {{armor:0.8}});");
                setup.Append($"setup.setFractions('{id}t', {{shield:0.8}});");
                foreach (var module in fit.Modules)
                    setup.Append($"setup.setModuleState('{id}','{module.Rack.ToString().ToLowerInvariant()}"
                        + $":{module.Index}','active');");
                if (mechanism == 3) setup.Append($"setup.setDroneState('{id}','drone:0',1);");
                if (mechanism is 0 or 5) continue;
                setup.Append($"setup.lock('{id}', '{id}t');");
                setup.Append(mechanism == 3 ? $"setup.setDroneTarget('{id}', 'drone:0', '{id}t');"
                    : $"setup.setModuleTarget('{id}', '{(mechanism == 6 ? "med:0" : "high:0")}', '{id}t');");
            }
        }
        for (var i = 0; i < 20; i++)
        {
            ships.Add(new("control" + i, "blue", "Recharge" + i, controls));
            setup.Append($"setup.place('control{i}', [{i},1000,0], [0,0,0]);");
        }
        var input = new ScenarioInput(17, 300,
            [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")], ships, Setup: setup.ToString());
        var session = CombatReplaySession.Open(Shared.Data, input);
        while (session.Tick < 300) session.Step("step" + session.Tick, session.Revision, 300, 30000);
        var frames = session.Frames(0, 300).Frames;
        Assert.Equal(100, session.Manifest.Entities.Count);
        Assert.Contains(frames.SelectMany(f => f.Events), e => e.Kind == "spawned");
        var largest = frames.Max(f => ReplayJson.Size(f with { Events = [] }) - 1);
        using var file = new ReplayTestFile(); session.Export(file.Path);
        var bytes = new FileInfo(file.Path).Length;
        output.WriteLine("max frame excluding events: {0} bytes; gzip 300s: {1}; projected hour: {2}",
            largest, bytes, bytes * 12);
        Assert.True(largest <= 60 * 1024, "Frame size: " + largest);
        Assert.True(bytes * 12 <= 40 * 1024 * 1024, "Projected gzip size: " + bytes * 12);
        Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
    }
}
