using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.Dogma.Segmented.SegmentedChecks;

namespace NEngine.Integration.Tests.Dogma.Conditional;

public sealed class ConditionalPrefixTests
{
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Actual_leaf_reads_alone_warm_129_chain_in_each_segment(bool qualificationWarm, bool userWarm)
    {
        var f = Chain();
        var result = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), [Key(1), Key(129)],
            [Key(1), Key(129)]);
        Assert.Equal(GraphError.None, result.Error);
        var descriptor = result.Value!;
        Assert.Equal(129, descriptor.Program.SlotCount);
        Assert.Equal(129, descriptor.Program.MaxDepth);
        var q = descriptor.CreateQualificationCursor();
        var u = descriptor.CreateUserCursor();
        Check(q, qualificationWarm);
        Check(u, userWarm);
        // A new session remains cold even when both older cursors succeeded.
        Assert.Equal(GraphError.UnsupportedQueryDepth, descriptor.CreateUserCursor().TryRoot(1).Error);

        void Check(ConditionalRootCursor cursor, bool warm)
        {
            var oracle = new DogmaEvaluator(f.Oracle);
            if (warm)
            {
                var leaf = cursor.TryRoot(0);
                Assert.True(leaf.Succeeded);
                Assert.Equal(new[] { Slot(1) }, leaf.DependencyPostOrderSlots);
                oracle.Evaluate("ship", 1);
            }
            var attempt = cursor.TryRoot(1);
            var oldPrefix = DogmaProgramCompiler.CompilePrefix(f.Input(), warm ? [Key(1), Key(129)] : [Key(129)]);
            Assert.Equal(oldPrefix.Error, attempt.Error);
            Assert.Equal(oldPrefix.Location, attempt.Location);
            if (warm)
            {
                Assert.Equal(Slot(129), attempt.RootSlot);
                Assert.Equal(Enumerable.Range(2, 128).Select(Slot), attempt.DependencyPostOrderSlots);
                Bits(oracle.Evaluate("ship", 129).Value, new AttributeState(descriptor.Program).Get(attempt.RootSlot));
                var repeated = cursor.TryRoot(1);
                Assert.True(repeated.Succeeded);
                Assert.Empty(repeated.DependencyPostOrderSlots);
            }
            else
            {
                Assert.False(attempt.Succeeded);
                Assert.Equal(-1, attempt.RootSlot);
                Assert.Empty(attempt.DependencyPostOrderSlots);
                Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(() =>
                    oracle.Evaluate("ship", 129)).Code);
            }
        }

        int Slot(int id) { Assert.True(descriptor.TrySlot(Key(id), out var slot)); return slot; }
    }

    [Fact]
    public void Unselected_cycle_does_not_truncate_later_candidates_or_prime_a_cursor()
    {
        var f = Chain();
        f.Attribute(130, 0); f.Attribute(131, 0); f.Attribute(132, 0);
        f.Modifier("a", 131, 130, 2); f.Modifier("b", 132, 130, 2);
        f.Modifier("loop", 132, 132, 2);
        var d = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), [Key(130)],
            [Key(130), Key(129), Key(1)]).Value!;
        Assert.Equal(129, d.Program.SlotCount);
        for (var i = 130; i <= 132; i++) Assert.False(d.TrySlot(Key(i), out _));
        var cursor = d.CreateUserCursor();
        Assert.Equal(GraphError.UnsupportedQueryDepth, cursor.TryRoot(1).Error);
        Assert.True(cursor.TryRoot(2).Succeeded);
        Assert.True(cursor.TryRoot(1).Succeeded);
        var failure = cursor.TryRoot(0);
        Assert.Equal(GraphError.UnsupportedCycle, failure.Error);
        Assert.Equal(Key(132).ToString(), failure.Location);
        Assert.Equal(-1, failure.RootSlot);
        Assert.Empty(failure.DependencyPostOrderSlots);
        var previous = cursor.TryRoot(1);
        Assert.True(previous.Succeeded);
        Assert.Equal("", previous.Location);
        Assert.Empty(previous.DependencyPostOrderSlots);
        Assert.True(d.CreateQualificationCursor().TryRoot(0).Error == GraphError.UnsupportedCycle);
    }

    [Fact]
    public void Physical_collection_is_not_limited_by_call_stack_or_128_guard()
    {
        var f = new GraphFixture();
        for (var i = 1; i <= 4096; i++)
        {
            f.Attribute(i, 1);
            if (i > 1) f.Modifier("m" + i, i - 1, i, 7);
        }
        var d = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), [], [Key(4096)]).Value!;
        Assert.Equal(4096, d.Program.SlotCount);
        Assert.Equal(4096, d.Program.MaxDepth);
        var attempt = d.CreateUserCursor().TryRoot(0);
        Assert.Equal(GraphError.UnsupportedQueryDepth, attempt.Error);
        Assert.Equal(Key(3968).ToString(), attempt.Location);
        Assert.Empty(attempt.DependencyPostOrderSlots);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Invalid_roots_are_cold_rejections_even_after_a_cyclic_candidate(bool qualification)
    {
        var f = new GraphFixture(); f.Attribute(1, 1); f.Modifier("loop", 1, 1, 2);
        var invalid = new[] { Key(1), Key(999) };
        var result = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(),
            qualification ? invalid : [Key(1)], qualification ? [] : invalid);
        Assert.Null(result.Value);
        Assert.Equal(GraphError.RootReference, result.Error);
        Assert.Equal(Key(999).ToString(), result.Location);
        Assert.Equal(qualification ? GraphRootSegment.Qualification : GraphRootSegment.User, result.InvalidSegment);
        Assert.Equal(1, result.InvalidRootIndex);
    }

    [Fact]
    public void Structural_error_precedes_roots_and_empty_candidates_produce_an_empty_program()
    {
        var f = Chain(); f.Modifier("invalid", 999, 1, 2);
        var invalid = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), [Key(999)], []);
        Assert.Null(invalid.Value);
        Assert.Equal(GraphError.ModifierReference, invalid.Error);
        Assert.Equal(GraphRootSegment.None, invalid.InvalidSegment);
        Assert.Equal(-1, invalid.InvalidRootIndex);
        var empty = DogmaProgramCompiler.CompileConditionalPrefix(Chain().Input(), [], []);
        Assert.Equal(GraphError.None, empty.Error);
        Assert.Equal(0, empty.Value!.Program.SlotCount);
        Assert.Empty(empty.Value.QualificationCandidates);
        Assert.Empty(empty.Value.UserCandidates);
    }
}
