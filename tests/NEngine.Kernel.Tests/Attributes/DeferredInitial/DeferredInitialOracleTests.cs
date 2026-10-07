using NEngine.Core;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes.DeferredInitial;

public sealed class DeferredInitialOracleTests
{
    [Theory]
    [InlineData(-1)] [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void EachOperationAndActualApplicationMatchFrozenOracle(int operation)
    {
        var fixture = new OracleCase(); var target = fixture.Slot(123.125); var source = fixture.Slot(1.2345);
        fixture.Modifier("a", target, source, operation);
        fixture.Slot(0, hasBase: false); // Unselected exclusive fault is physically in this same program.
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, source, target);
        DeferredInitialAssertions.Oracle(fixture, trace, target);
        Assert.DoesNotContain(trace.Slots, s => s.Slot == 2);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void PenaltyGroupsSignsTiesAndNeutralFactorsMatchFrozenBits(bool stackable)
    {
        var fixture = new OracleCase(); var target = fixture.Slot(300, stackable);
        var values = new[] { 1.3, 0.7, 1.3, 0.4, 1.2, 0.9, 1.0 };
        for (var i = 0; i < values.Length; i++)
            fixture.Modifier("m" + (values.Length - i), target, fixture.Slot(values[i]), 4,
                true, "g" + (i % 2), i % 2);
        fixture.Slot(0, hasBase: false);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 2, 3, 4, 5, 6, 7, 0);
        DeferredInitialAssertions.Oracle(fixture, trace, target);
        Assert.Equal(stackable ? 0 : 6, trace.Events.Count(e => e.Kind == AttributeReplayKind.Penalty));
        Assert.DoesNotContain(trace.Events, e => e.Slot == 8);
    }

    [Theory]
    [InlineData(-1)] [InlineData(7)]
    public void IdenticalSignedZeroAssignmentsRetainBitsAndBothApplications(int operation)
    {
        var fixture = new OracleCase(); fixture.Slot(5);
        fixture.Modifier("a", 0, fixture.Slot(-0.0), operation);
        fixture.Modifier("b", 0, fixture.Slot(-0.0), operation);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 2, 0);
        DeferredInitialAssertions.Oracle(fixture, trace, 0);
        DeferredInitialAssertions.Bits(-0.0, trace.Slots[0].Value);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void SelectedZeroDivisorFaultsAtTheOriginalFactorPhase(bool penalized)
    {
        var fixture = new OracleCase(); fixture.Slot(5, !penalized);
        fixture.Modifier("a", 0, fixture.Slot(0), 1, true);
        Assert.Equal("DOGMA_DIVIDE_BY_ZERO", Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 0, 1, 0);
        Assert.Equal(AttributeFault.DivideByZero, trace.Slots[0].Fault); Assert.Null(trace.Slots[0].Value);
        var action = Assert.Single(trace.Events, e => e.Slot == 0 && e.Kind ==
            (penalized ? AttributeReplayKind.PenaltyFactor : AttributeReplayKind.Factor));
        Assert.Equal(AttributeFault.DivideByZero, action.Fault); Assert.Null(action.Result);
        Assert.DoesNotContain(trace.Events, e => e.Kind == AttributeReplayKind.Apply);
    }

    [Fact]
    public void AllSourcesResolveBeforeArithmeticAndFaultPrecedenceMatchesFrozen()
    {
        var fixture = new OracleCase(); fixture.Slot(1, false);
        fixture.Modifier("divide", 0, fixture.Slot(0), 1, true);
        fixture.Modifier("missing", 0, fixture.Slot(0, hasBase: false), 7);
        Assert.Equal("DOGMA_DEFAULT_MISSING", Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 2, 0);
        Assert.Equal(AttributeFault.DefaultMissing, trace.Slots[0].Fault);
        Assert.Equal(new[] { AttributeReplayKind.SlotStart, AttributeReplayKind.Source,
            AttributeReplayKind.Source, AttributeReplayKind.SlotEnd },
            trace.Events.Where(e => e.Slot == 0).Select(e => e.Kind));
    }

    [Fact]
    public void SignedZeroConflictKeepsEarlierActualArithmeticAndStopsAssignment()
    {
        var fixture = new OracleCase(); fixture.Slot(2);
        fixture.Modifier("add", 0, fixture.Slot(3), 2);
        fixture.Modifier("a", 0, fixture.Slot(+0.0), 7);
        fixture.Modifier("b", 0, fixture.Slot(-0.0), 7);
        Assert.Equal("DOGMA_ASSIGNMENT_CONFLICT", Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 2, 3, 0);
        Assert.Equal(AttributeFault.AssignmentConflict, trace.Slots[0].Fault); Assert.Null(trace.Slots[0].Value);
        DeferredInitialAssertions.Bits(5, Assert.Single(trace.Events, e => e.Kind == AttributeReplayKind.Apply).Result);
        var conflict = Assert.Single(trace.Events, e => e.Kind == AttributeReplayKind.AssignmentCheck);
        DeferredInitialAssertions.Bits(+0.0, conflict.Input); DeferredInitialAssertions.Bits(-0.0, conflict.Operand);
    }

    [Fact]
    public void NonFiniteAttemptIsActualButFaultedSlotHasNoNumericResult()
    {
        var fixture = new OracleCase(); fixture.Slot(double.MaxValue);
        fixture.Modifier("a", 0, fixture.Slot(2), 4);
        Assert.Equal("NON_FINITE", Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 0);
        Assert.Equal(AttributeFault.NonFinite, trace.Slots[0].Fault); Assert.Null(trace.Slots[0].Value);
        var apply = Assert.Single(trace.Events, e => e.Kind == AttributeReplayKind.Apply);
        DeferredInitialAssertions.Bits(double.PositiveInfinity, apply.Result);
        Assert.Null(trace.Events.Last(e => e.Slot == 0).Result);
    }
}
