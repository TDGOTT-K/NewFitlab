using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes;

/// <summary>Bounded arithmetic contract sample, not complete Dogma/EVE acceptance.</summary>
public sealed class OracleDifferentialTests
{
    [Theory]
    [InlineData(-1)] [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void EveryOperationMatchesFrozenRawOracle(int operation)
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(123.125);
        var source = fixture.Slot(1.2345);
        fixture.Modifier("a", target, source, operation);
        EqualBits(fixture.Expected(target), fixture.Actual().Get(target));
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void PenaltiesGroupsSignsAndTiesMatchFrozenOracle(bool stackable)
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(300, stackable);
        var values = new[] { 1.3, 0.7, 1.3, 0.4, 1.2, 0.9, 1.0 };
        for (var i = 0; i < values.Length; i++)
        {
            var source = fixture.Slot(values[i]);
            fixture.Modifier("m" + (values.Length - i), target, source, 4, true, "g" + (i % 2), i % 2);
        }
        EqualBits(fixture.Expected(target), fixture.Actual().Get(target));
    }

    [Fact]
    public void AssignmentConflictIncludesSignedZero()
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(1);
        fixture.Modifier("a", target, fixture.Slot(0.0), 7);
        fixture.Modifier("b", target, fixture.Slot(-0.0), 7);
        Assert.Equal("DOGMA_ASSIGNMENT_CONFLICT", Assert.Throws<EngineException>(() => fixture.Expected(target)).Code);
        Assert.Equal(AttributeFault.AssignmentConflict, fixture.Actual().FaultOf(target));
    }

    [Fact]
    public void AllSourcesResolveBeforeArithmeticAndFaultsKeepPrecedence()
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(1);
        fixture.Modifier("a", target, fixture.Slot(0), 1);
        fixture.Modifier("b", target, fixture.Slot(0, hasBase: false), 7);
        Assert.Equal("DOGMA_DEFAULT_MISSING", Assert.Throws<EngineException>(() => fixture.Expected(target)).Code);
        Assert.Equal(AttributeFault.DefaultMissing, fixture.Actual().FaultOf(target));
    }

    [Fact]
    public void GuardFlipMatchesRebuiltOracleAndUnrelatedSlotsStayClean()
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(10);
        fixture.Slot(99);
        fixture.Modifier("guarded", target, fixture.Slot(3), 2, guard: 1);
        var state = fixture.Actual();
        EqualBits(10, state.Get(target));
        var before = state.RecomputeCount;
        state.SetGuard(0, true);
        state.Settle();
        EqualBits(fixture.Expected(target), state.Get(target));
        Assert.Equal(before + 1, state.RecomputeCount);
        state.SetGuard(0, true);
        state.Settle();
        Assert.Equal(before + 1, state.RecomputeCount);
    }

    [Fact]
    public void DynamicModifiersInterleaveWithStaticAndCanBeRemoved()
    {
        var fixture = new OracleCase();
        var target = fixture.Slot(1e16);
        fixture.Modifier("a", target, fixture.Slot(-1e16), 2);
        fixture.Modifier("c", target, fixture.Slot(3), 2);
        var state = fixture.Actual();
        var handle = state.AddDynamic(target, "b", ModifierOperation.ModAdd, false, 0, 1);
        state.Settle();
        var source = fixture.Slot(1);
        fixture.Graph.Modifiers.Add(new DogmaModifier("b", "ship", source + 1, "ship", target + 1, 2, false, 0));
        EqualBits(fixture.Expected(target), state.Get(target));
        state.RemoveDynamic(handle);
        state.Settle();
        fixture.Graph.Modifiers.RemoveAll(m => m.Id == "b");
        EqualBits(fixture.Expected(target), state.Get(target));
    }

    [Fact]
    public void ThirtyTwoSeededAcyclicGraphsMatchSlotBits()
    {
        for (var seed = 0; seed < 32; seed++)
        {
            var random = new Random(seed);
            var fixture = new OracleCase();
            for (var slot = 0; slot < 8; slot++)
            {
                fixture.Slot(random.NextDouble() * 10 + 1);
                for (var source = 0; source < slot; source++)
                    if (random.Next(3) == 0) fixture.Modifier($"{slot}:{source}", slot, source, 2);
            }
            var state = fixture.Actual();
            for (var slot = 0; slot < 8; slot++) EqualBits(fixture.Expected(slot), state.Get(slot));
        }
    }

    private static void EqualBits(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
}
