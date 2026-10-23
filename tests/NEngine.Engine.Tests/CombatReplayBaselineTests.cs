using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatReplayBaselineTests
{
    [Theory]
    [InlineData("active", 0.675)]
    [InlineData("overload", 0.61)]
    public void Explicit_activation_keeps_equipped_base_and_each_frame_reconstructs_current_resonances(
        string state, double em)
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, hardener]\n\nMultispectrum Shield Hardener II\n");
        var input = Input(fit, "online");
        var online = CombatReplaySession.Open(Shared.Data, input);
        var active = CombatReplaySession.Open(Shared.Data, input with { Setup = Setup(state) });
        Assert.Equal(ReplayJson.Bytes(online.Manifest.Entities[0].Base),
            ReplayJson.Bytes(active.Manifest.Entities[0].Base));
        Assert.Empty(online.InitialFrame.Entities[0].Cur);
        Assert.Equal(1, Current(online, online.InitialFrame, "shieldEmResonance"));
        var values = new[] { ("shieldEmResonance", em), ("shieldExResonance", em * 0.5),
            ("shieldKiResonance", em * 0.6), ("shieldThResonance", em * 0.8) };
        active.Step("all", 0, 3);
        foreach (var frame in active.Frames(0, 3).Frames.Reverse())
        {
            Assert.Equal(values.Select(v => v.Item1), frame.Entities[0].Cur.Keys);
            if (frame.Tick > 0) Assert.NotSame(active.InitialFrame.Entities[0].Cur, frame.Entities[0].Cur);
            foreach (var (key, expected) in values)
            {
                Assert.Equal(expected, frame.Entities[0].Cur[key]!.Value, 12);
                Assert.Equal(expected, Current(active, frame, key), 12);
            }
        }
        using var file = new ReplayTestFile(); active.Export(file.Path); file.Verify();
        online.Export(file.Path); file.Verify();
        active.Export(file.Path); var lines = file.Read();
        lines[0]["manifest"]!["entities"]![0]!["base"]!["shieldEmResonance"] = em;
        file.Write(lines); Assert.False(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
    }

    [Theory]
    [InlineData("[Rifter, shield]\n\nSmall Shield Extender II\n", "shield", 0)]
    [InlineData("[Rifter, cap]\n\nSmall Cap Battery II\n", "capacitor", 482)]
    public void Offline_equipment_and_fraction_changes_preserve_fitted_capacity(string eft, string key, int attr)
    {
        var fit = CombatReplaySessionTests.Fit(eft);
        var online = CombatReplaySession.Open(Shared.Data, Input(fit, "online"));
        var offline = CombatReplaySession.Open(Shared.Data, Input(fit, "offline"));
        Assert.True(online.Manifest.Entities[0].Base[key] > offline.Manifest.Entities[0].Base[key]);
        foreach (var session in new[] { online, offline })
        {
            var capacity = Current(session, session.InitialFrame, key);
            Assert.Equal(capacity * 0.5, attr == 482 ? session.InitialFrame.Entities[0].Cap
                : session.InitialFrame.Entities[0].Hp![0]);
            Assert.Empty(session.InitialFrame.Entities[0].Cur);
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
    }

    private static ScenarioInput Input(FitEvalRequest fit, string state) =>
        new(17, 3, [new("red", "Red", "#c44")], [new("a", "red", "A", fit)], Setup: Setup(state));
    private static string Setup(string state) => $"setup.setModuleState('a','med:0','{state}');"
        + "setup.setFractions('a',{shield:0.5,armor:0.5,hull:0.5,capacitor:0.5});";
    private static double Current(CombatReplaySession session, ReplayFrame frame, string key) =>
        (frame.Entities[0].Cur.TryGetValue(key, out var value) ? value : session.Manifest.Entities[0].Base[key])!.Value;
}
