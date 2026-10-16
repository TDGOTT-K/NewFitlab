using NEngine.Dogma.Fit;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatReplayMagnitudeTests
{
    [Fact]
    public void Contribution_query_uses_static_competition_guards_sign_groups_and_actual_order_without_mutating_state()
    {
        var builder = new AttributeProgramBuilder();
        var slot = builder.AddSlot(100, true, false);
        builder.AddConstantModifier(slot, "a", ModifierOperation.PostPercent, true, 2, -60, guard: 1);
        var state = new AttributeState(builder.Build().Program!);
        var weak = state.AddDynamic(slot, "weak", ModifierOperation.PostPercent, true, 2, -30);
        var strong = state.AddDynamic(slot, "strong", ModifierOperation.PostPercent, true, 2, -60);
        var positive = state.AddDynamic(slot, "positive", ModifierOperation.PostPercent, true, 2, 80);
        state.Settle();
        Assert.Equal(Fraction(-60), state.DynamicMagnitude(strong));
        Assert.Equal(Fraction(-30) * StackingPenalty.ForRank(1), state.DynamicMagnitude(weak));
        state.SetGuard(0, true);
        state.Settle();
        var hash = Hash(state);
        var recomputations = state.RecomputeCount;
        Assert.Equal(Fraction(-60) * StackingPenalty.ForRank(1), state.DynamicMagnitude(strong));
        Assert.Equal(Fraction(-30) * StackingPenalty.ForRank(2), state.DynamicMagnitude(weak));
        Assert.Equal(Fraction(80), state.DynamicMagnitude(positive));
        Assert.Equal(hash, Hash(state));
        Assert.Equal(recomputations, state.RecomputeCount);
        var fork = new AttributeState(state.Program);
        fork.Restore(state.Capture());
        Assert.Equal(state.DynamicMagnitude(weak), fork.DynamicMagnitude(weak));
        state.SetDynamicValue(strong, 0);
        state.Settle();
        Assert.Equal(0, state.DynamicMagnitude(strong));
        Assert.Equal(Fraction(-30) * StackingPenalty.ForRank(1), state.DynamicMagnitude(weak));
    }

    [Theory]
    [InlineData("Stasis Webifier I", "Stasis Webifier II", "maxSpeed")]
    [InlineData("Target Painter I", "Target Painter II", "signatureRadius")]
    [InlineData("Remote Sensor Dampener I", "Remote Sensor Dampener II", "lockRange,scanResolution")]
    public void Sources_report_ranked_magnitudes_and_rerank_without_refresh_after_stop(
        string weakModule, string strongModule, string fields)
    {
        var input = CombatReplaySessionTests.Webs();
        var weak = input.Ships[0] with
            { Fit = CombatReplaySessionTests.Fit("[Rifter, weak]\n\n" + weakModule + "\n", true) };
        var strong = input.Ships[1] with
            { Fit = CombatReplaySessionTests.Fit("[Rifter, strong]\n\n" + strongModule + "\n", true) };
        var third = strong with { Id = "d", Name = "D" };
        var target = input.Ships[2];
        var rawWeak = Assert.Single(CombatReplaySession.Open(Shared.Data,
            input with { Ships = [weak, target], Setup = CombatReplaySessionTests.Targets("a") })
            .InitialFrame.ActiveEffects).Magnitude;
        var rawStrong = Assert.Single(CombatReplaySession.Open(Shared.Data,
            input with { Ships = [strong, target], Setup = CombatReplaySessionTests.Targets("b") })
            .InitialFrame.ActiveEffects).Magnitude;
        var session = CombatReplaySession.Open(Shared.Data, input with { Ships = [weak, strong, third, target],
            Setup = CombatReplaySessionTests.Targets("a", "b", "d") });
        var initial = session.InitialFrame;
        var initialBytes = ReplayJson.Bytes(initial);
        foreach (var field in fields.Split(','))
        {
            Assert.Equal(rawWeak[field] * StackingPenalty.ForRank(2), Effect(initial, "a").Magnitude[field]);
            Assert.Equal(rawStrong[field], Effect(initial, "b").Magnitude[field]);
            Assert.Equal(rawStrong[field] * StackingPenalty.ForRank(1), Effect(initial, "d").Magnitude[field]);
            AssertComposed(session, initial, field);
        }
        var cycleEnd = Effect(initial, "b").CycleUs;
        session.Apply("stop-strong", 0, "red", [new("b", "deactivate", "med:0")]);
        var pending = Assert.Single(session.Step("request", 1).Frames);
        Assert.Equal(3, pending.ActiveEffects.Count);
        var frame = session.Step("step", 2, (int)((cycleEnd + 999999) / 1000000) - 1).Frames.Last();
        Assert.Equal(2, frame.ActiveEffects.Count);
        foreach (var field in fields.Split(','))
        {
            Assert.Equal(rawWeak[field] * StackingPenalty.ForRank(1), Effect(frame, "a").Magnitude[field]);
            Assert.Equal(rawStrong[field], Effect(frame, "d").Magnitude[field]);
            AssertComposed(session, frame, field);
        }
        Assert.Equal(Effect(pending, "a").EffectId, Effect(initial, "a").EffectId);
        Assert.Equal(cycleEnd, Effect(frame, "a").CycleStartUs);
        Assert.Equal(initialBytes, ReplayJson.Bytes(session.Frames(0, 0).Frames.Single()));
    }

    [Fact]
    public void Tracking_disruption_reports_applied_weapon_channels_and_multiple_sources_are_not_admitted()
    {
        var input = CombatReplaySessionTests.Webs();
        var source = input.Ships[0] with { Fit = CombatReplaySessionTests.Fit(
            "[Arbitrator, disrupt]\n\nTracking Disruptor II\n", true) };
        var target = input.Ships[2] with { Fit = CombatReplaySessionTests.Fit(
            "[Rifter, gun]\nTracking Enhancer II\n\n200mm AutoCannon II, EMP S\n") };
        input = input with { Setup = CombatReplaySessionTests.Targets("a")
            + "setup.setModuleState('c','high:0','active');" };
        var session = CombatReplaySession.Open(Shared.Data, input with { Ships = [source, target] });
        var magnitude = Assert.Single(session.InitialFrame.ActiveEffects).Magnitude;
        Assert.True(magnitude["tracking"] < 0);
        Assert.True(magnitude["optimal"] < 0);
        Assert.True(magnitude["falloff"] < 0);
        var stopped = CombatReplaySession.Open(Shared.Data, input with { Ships = [source, target],
            Setup = input.Setup + "setup.setModuleState('a','med:0','online');" });
        Assert.Empty(stopped.InitialFrame.ActiveEffects);
        var duplicate = source with { Id = "b", Name = "B" };
        var invalid = input with { Ships = [source, duplicate, target],
            Setup = CombatReplaySessionTests.Targets("a", "b") };
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, invalid));
        Assert.Equal("UNSUPPORTED_MECHANISM", fault.Code);
        Assert.Equal("a/med:0", fault.Path);
        var offline = CombatReplaySession.Open(Shared.Data, invalid with { AllowOfflineUnsupported = true });
        Assert.Equal(2, offline.Manifest.Degraded.Count);
        Assert.Empty(offline.InitialFrame.ActiveEffects);
    }

    private static ActiveEffect Effect(ReplayFrame frame, string source) =>
        Assert.Single(frame.ActiveEffects, e => e.SourceId == source);

    private static void AssertComposed(CombatReplaySession session, ReplayFrame frame, string field)
    {
        var value = session.Manifest.Entities.Single(e => e.Id == "c").Base[field]!.Value;
        foreach (var effect in frame.ActiveEffects) value *= 1 + effect.Magnitude[field];
        var current = frame.Entities.Single(e => e.Id == "c").Cur[field]!.Value;
        Assert.InRange(Math.Abs(value - current), 0, Math.Abs(current) * 1e-12);
    }

    private static double Fraction(double percent) => (1 + percent / 100) - 1;
    private static string Hash(AttributeState state)
    {
        using var writer = new StateWriter();
        state.WriteState(writer);
        return writer.Finish();
    }
}
