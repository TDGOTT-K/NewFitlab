using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes.Replay;

public sealed class ReplayOracleTests
{
    [Theory]
    [InlineData(-1)] [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void ActualStepsMatchIndependentFrozenOracle(int operation)
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(123.125);
        fixture.Modifier("a", target, fixture.Slot(1.2345), operation);
        Check(fixture, target);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void GroupsSignsTiesAndNeutralFactorsHaveExactFrozenSteps(bool stackable)
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(300, stackable);
        var values = new[] { 1.3, 0.7, 1.3, 0.4, 1.2, 0.9, 1.0 };
        for (var i = 0; i < values.Length; i++)
            fixture.Modifier("m" + (values.Length - i), target, fixture.Slot(values[i]), 4,
                true, "g" + (i % 2), i % 2);
        var replay = Check(fixture, target);
        var events = replay.Events.Where(e => e.Slot == target).ToArray();
        Assert.Equal(7, events.Count(e => e.Kind == AttributeReplayKind.Source));
        Assert.Equal(stackable ? 0 : 7, events.Count(e => e.Kind == AttributeReplayKind.PenaltyFactor));
        Assert.Equal(stackable ? 0 : 6, events.Count(e => e.Kind == AttributeReplayKind.Penalty));
        var firstApply = Array.FindIndex(events, e => e.Kind == AttributeReplayKind.Apply);
        Assert.All(events.Where(e => e.Kind == AttributeReplayKind.Source),
            e => Assert.True(Array.IndexOf(events, e) < firstApply));
        Assert.All(events.Where(e => e.Kind == AttributeReplayKind.Penalty),
            e => Assert.True(Array.IndexOf(events, e) < firstApply));
        if (!stackable)
            Assert.Equal(new[] { 0, 1, 2, 0, 1, 2 },
                events.Where(e => e.Kind == AttributeReplayKind.Penalty).Select(e => e.Rank!.Value));
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void InitialGuardsPreserveActualSkippedAndActiveModifierIds(bool on)
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(10);
        fixture.Modifier("a", target, fixture.Slot(2), 2, guard: 1);
        fixture.Modifier("b", target, fixture.Slot(3), 2, guard: -1);
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(fixture.Builder.Build().Program!);
        var applied = Assert.Single(replay.Events, e => e.Slot == target && e.Kind == AttributeReplayKind.Apply);
        Assert.Equal("b", applied.ModifierId);
        Bits(13, replay.Slots[target].Value);
        // A separate normal state can later change guards; replay never observes runtime mutations.
        var ordinary = fixture.Actual(); ordinary.SetGuard(0, on); ordinary.Settle();
        Bits(on ? 12 : 13, ordinary.Get(target));
        Bits(13, replay.Slots[target].Value);
    }

    [Fact]
    public void SourceFaultStopsBeforeRankingAndArithmetic()
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(1, false);
        fixture.Modifier("a", target, fixture.Slot(0), 1, true);
        fixture.Modifier("b", target, fixture.Slot(0, hasBase: false), 7);
        Assert.Equal("DOGMA_DEFAULT_MISSING", Assert.Throws<EngineException>(() => fixture.Expected(target)).Code);
        var replay = EqualOrdinary(fixture.Builder.Build().Program!);
        var events = replay.Events.Where(e => e.Slot == target).ToArray();
        Assert.Equal(new[] { AttributeReplayKind.SlotStart, AttributeReplayKind.Source,
            AttributeReplayKind.Source, AttributeReplayKind.SlotEnd }, events.Select(e => e.Kind));
        Assert.Null(events[2].Result); Assert.Equal(AttributeFault.DefaultMissing, events[2].Fault);
        Assert.Null(replay.Slots[target].Value);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ZeroDivisorStopsAtTheActualFactorPhase(bool penalized)
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(5, !penalized);
        fixture.Modifier("a", target, fixture.Slot(0), 1, true);
        Assert.Equal("DOGMA_DIVIDE_BY_ZERO", Assert.Throws<EngineException>(() => fixture.Expected(target)).Code);
        var replay = EqualOrdinary(fixture.Builder.Build().Program!);
        var fault = Assert.Single(replay.Events, e => e.Slot == target &&
            e.Kind == (penalized ? AttributeReplayKind.PenaltyFactor : AttributeReplayKind.Factor));
        Assert.Equal(AttributeFault.DivideByZero, fault.Fault); Assert.Null(fault.Result);
        Assert.DoesNotContain(replay.Events, e => e.Slot == target && e.Kind == AttributeReplayKind.Apply);
    }

    [Fact]
    public void SignedZeroAssignmentConflictKeepsEarlierOperationAndStopsConflictGroup()
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(2);
        fixture.Modifier("add", target, fixture.Slot(3), 2);
        fixture.Modifier("a", target, fixture.Slot(+0.0), 7);
        fixture.Modifier("b", target, fixture.Slot(-0.0), 7);
        Assert.Equal("DOGMA_ASSIGNMENT_CONFLICT", Assert.Throws<EngineException>(() => fixture.Expected(target)).Code);
        var replay = EqualOrdinary(fixture.Builder.Build().Program!);
        var applied = Assert.Single(replay.Events, e => e.Slot == target && e.Kind == AttributeReplayKind.Apply);
        Assert.Equal("add", applied.ModifierId); Bits(5, applied.Result);
        var conflict = Assert.Single(replay.Events, e => e.Slot == target &&
            e.Kind == AttributeReplayKind.AssignmentCheck);
        Assert.Equal("b", conflict.ModifierId); Assert.Equal(AttributeFault.AssignmentConflict, conflict.Fault);
        Bits(+0.0, conflict.Input); Bits(-0.0, conflict.Operand);
    }

    [Fact]
    public void NonFiniteAttemptIsRetainedButFaultedSlotHasNoNumericResult()
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(double.MaxValue);
        fixture.Modifier("a", target, fixture.Slot(2), 4);
        Assert.Equal("NON_FINITE", Assert.Throws<EngineException>(() => fixture.Expected(target)).Code);
        var replay = EqualOrdinary(fixture.Builder.Build().Program!);
        var applied = Assert.Single(replay.Events, e => e.Slot == target && e.Kind == AttributeReplayKind.Apply);
        Assert.Equal(AttributeFault.NonFinite, applied.Fault); Bits(double.PositiveInfinity, applied.Result);
        Assert.Null(replay.Slots[target].Value);
        Assert.Null(replay.Events.Last(e => e.Slot == target).Result);
    }

    [Fact]
    public void PenaltyFailureWinsBeforeConflictingAssignmentGroupIsChecked()
    {
        var fixture = new OracleCase(); var target = fixture.Slot(5, false);
        fixture.Modifier("a", target, fixture.Slot(+0.0), -1);
        fixture.Modifier("b", target, fixture.Slot(-0.0), -1);
        fixture.Modifier("c", target, fixture.Slot(0), 1, true);
        Assert.Equal("DOGMA_DIVIDE_BY_ZERO", Assert.Throws<EngineException>(() => fixture.Expected(target)).Code);
        var replay = EqualOrdinary(fixture.Builder.Build().Program!);
        var events = replay.Events.Where(e => e.Slot == target).ToArray();
        Assert.Equal(3, events.Count(e => e.Kind == AttributeReplayKind.Source));
        Assert.Equal(AttributeFault.DivideByZero,
            Assert.Single(events, e => e.Kind == AttributeReplayKind.PenaltyFactor).Fault);
        Assert.DoesNotContain(events, e => e.Kind is AttributeReplayKind.AssignmentCheck or AttributeReplayKind.Apply);
    }

    [Theory]
    [InlineData(-1)] [InlineData(7)]
    public void IdenticalAssignmentsKeepEverySourceAndApplication(int operation)
    {
        var fixture = new OracleCase(); var target = fixture.Slot(5);
        fixture.Modifier("a", target, fixture.Slot(-0.0), operation);
        fixture.Modifier("b", target, fixture.Slot(-0.0), operation);
        var replay = Check(fixture, target);
        var events = replay.Events.Where(e => e.Slot == target).ToArray();
        Assert.Equal(2, events.Count(e => e.Kind == AttributeReplayKind.Source));
        Assert.Equal(2, events.Count(e => e.Kind == AttributeReplayKind.Apply));
        Assert.Equal(AttributeFault.None,
            Assert.Single(events, e => e.Kind == AttributeReplayKind.AssignmentCheck).Fault);
        Bits(-0.0, replay.Slots[target].Value);
    }

    private static AttributeEvaluationReplay Check(OracleCase fixture, int target)
    {
        var expected = new DogmaEvaluator(fixture.Graph).Evaluate("ship", target + 1);
        var actual = EqualOrdinary(fixture.Builder.Build().Program!);
        Bits(expected.Value, actual.Slots[target].Value);
        var steps = actual.Events.Where(e => e.Slot == target && e.Kind == AttributeReplayKind.Apply).ToArray();
        Assert.Equal(expected.Steps.Count, steps.Length);
        for (var i = 0; i < steps.Length; i++)
        {
            var step = expected.Steps[i]; var received = steps[i];
            Assert.Equal(step.ModifierId, received.ModifierId);
            Assert.Equal((ModifierOperation)step.Operation, received.Operation);
            Assert.Equal(AttributeFault.None, received.Fault);
            Bits(step.SourceValue, received.Operand); Bits(step.Penalty, received.Penalty);
            Bits(step.Before, received.Input); Bits(step.After, received.Result);
            if (step.Operation is 0 or 1 or 4 or 5 or 6)
            {
                var expectedFactor = step.Operation is 1 or 5 ? 1 / step.SourceValue
                    : step.Operation == 6 ? 1 + step.SourceValue / 100 : step.SourceValue;
                Bits(expectedFactor, received.Factor);
                var factor = Assert.Single(actual.Events, e => e.Slot == target &&
                    e.Kind == AttributeReplayKind.Factor && e.ModifierId == step.ModifierId);
                Bits(step.SourceValue, factor.Input); Bits(expectedFactor, factor.Result);
                Assert.Equal(AttributeFault.None, factor.Fault);
            }
            else Assert.Null(received.Factor);
            var source = Assert.Single(actual.Events, e => e.Slot == target &&
                e.Kind == AttributeReplayKind.Source && e.ModifierId == step.ModifierId);
            Bits(step.SourceValue, source.Result);
        }
        return actual;
    }

    internal static AttributeEvaluationReplay EqualOrdinary(AttributeProgram program)
    {
        var state = new AttributeState(program);
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(program);
        Assert.Equal(program.SlotCount, replay.Slots.Count);
        for (var i = 0; i < program.SlotCount; i++)
        {
            Assert.Equal(i, replay.Slots[i].Slot); Assert.Equal(state.FaultOf(i), replay.Slots[i].Fault);
            if (state.FaultOf(i) == AttributeFault.None) Bits(state.Get(i), replay.Slots[i].Value);
            else Assert.Null(replay.Slots[i].Value);
        }
        return replay;
    }

    internal static void Bits(double expected, double? actual)
    {
        Assert.True(actual.HasValue);
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual.Value));
    }
}
