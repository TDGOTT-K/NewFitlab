using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.Dogma.GraphFixture;
using static NEngine.Integration.Tests.Dogma.Segmented.SegmentedChecks;

namespace NEngine.Integration.Tests.Dogma.Conditional;

public sealed class ConditionalTraversalTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Formula_ast_depth_and_bound_queries_preserve_the_128_attribute_boundary(bool formula)
    {
        var f = new GraphFixture();
        for (var i = 1; i <= 129; i++)
        {
            f.Attribute(i, 1, lower: !formula && i > 1 ? i - 1 : null);
            if (!formula || i == 1) continue;
            var expression = Reference(i - 1);
            for (var j = 0; j < 10; j++) expression = Binary("add", Constant(0), expression);
            f.Modifier("m" + i, i, i, 7, expression);
        }
        var d = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), [],
            [Key(1), Key(128), Key(129)]).Value!;
        var cursor = d.CreateUserCursor();
        var cold = cursor.TryRoot(2);
        Assert.Equal(GraphError.UnsupportedQueryDepth, cold.Error);
        Assert.Equal(Key(1).ToString(), cold.Location);
        Assert.Empty(cold.DependencyPostOrderSlots);
        var boundary = cursor.TryRoot(1);
        Assert.True(boundary.Succeeded);
        Assert.Equal(128, boundary.DependencyPostOrderSlots.Count);
        Assert.True(cursor.TryRoot(2).Succeeded);
        var leafWarm = d.CreateUserCursor();
        Assert.True(leafWarm.TryRoot(0).Succeeded);
        var warm = leafWarm.TryRoot(2);
        Assert.True(warm.Succeeded);
        Assert.Equal(128, warm.DependencyPostOrderSlots.Count);
        var oracle = new DogmaEvaluator(f.Oracle);
        oracle.Evaluate("ship", 1);
        Bits(oracle.Evaluate("ship", 129).Value, new AttributeState(d.Program).Get(warm.RootSlot));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Failed_cycle_or_depth_rolls_back_siblings_and_preserves_prior_success(bool cycle)
    {
        var f = Chain();
        f.Attribute(200, 0); f.Attribute(201, 0); f.Attribute(202, 0);
        f.Modifier("a", 1, 200, 2);
        f.Modifier("b", cycle ? 201 : 129, 200, 2);
        f.Modifier("loop", 201, 201, 2);
        var roots = new[] { Key(202), Key(200), Key(129), Key(1) };
        var d = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), roots, roots).Value!;
        var cursor = d.CreateQualificationCursor();
        var prior = cursor.TryRoot(0);
        Assert.True(prior.Succeeded);
        var failed = cursor.TryRoot(1);
        Assert.Equal(cycle ? GraphError.UnsupportedCycle : GraphError.UnsupportedQueryDepth, failed.Error);
        Assert.Equal(Key(cycle ? 201 : 2).ToString(), failed.Location);
        Assert.Empty(failed.DependencyPostOrderSlots);
        Assert.Equal(-1, failed.RootSlot);
        var retained = cursor.TryRoot(0);
        Assert.True(retained.Succeeded);
        Assert.Empty(retained.DependencyPostOrderSlots);
        Assert.Equal(prior.RootSlot, retained.RootSlot);
        // The successful first sibling of the failed attempt must not warm a subsequent 129-chain root.
        Assert.Equal(Key(1).ToString(), cursor.TryRoot(2).Location);
        var leaf = cursor.TryRoot(3);
        Assert.True(leaf.Succeeded);
        Assert.Single(leaf.DependencyPostOrderSlots);
        Assert.True(cursor.TryRoot(2).Succeeded);
        Assert.Equal(GraphError.UnsupportedQueryDepth, d.CreateUserCursor().TryRoot(2).Error);
        Assert.Single(prior.DependencyPostOrderSlots); // Later attempts never mutate an earlier result.
    }

    [Fact]
    public void Depth_guard_precedes_cycle_at_the_128_boundary()
    {
        var f = new GraphFixture();
        for (var i = 1; i <= 128; i++)
        {
            f.Attribute(i, 0);
            f.Modifier("m" + i, i == 1 ? 128 : i - 1, i, 2);
        }
        var d = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), [], [Key(128)]).Value!;
        Assert.Equal(0, d.Program.SlotCount);
        var failed = d.CreateUserCursor().TryRoot(0);
        var original = DogmaProgramCompiler.CompilePrefix(f.Input(), [Key(128)]);
        Assert.Equal(GraphError.UnsupportedQueryDepth, failed.Error);
        Assert.Equal(original.Error, failed.Error);
        Assert.Equal(original.Location, failed.Location);
        Assert.Empty(failed.DependencyPostOrderSlots);
    }

    [Fact]
    public void Modifier_operation_id_formula_argument_and_bound_orders_match_frozen_traversal()
    {
        var f = new GraphFixture();
        for (var i = 1; i <= 7; i++) f.Attribute(i, i);
        f.Attribute(8, 0, lower: 6, upper: 7);
        // Input order differs from operation/id order; formula nominal source is deliberately cyclic.
        f.Modifier("z", 5, 8, 3);
        f.Modifier("b", 4, 8, 2);
        f.Modifier("a", 8, 8, 2, Binary("add", Reference(3),
            Binary("add", Reference(1), Binary("add", Reference(3), Reference(2)))));
        var d = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), [], [Key(8), Key(3)]).Value!;
        var cursor = d.CreateUserCursor();
        var read = cursor.TryRoot(0);
        Assert.True(read.Succeeded);
        Assert.Equal(new[] { 3, 1, 2, 4, 5, 6, 7, 8 },
            read.DependencyPostOrderSlots.Select(s => d.Key(s).Attribute));
        Assert.Empty(cursor.TryRoot(1).DependencyPostOrderSlots);
        var expected = new DogmaEvaluator(f.Oracle).Evaluate("ship", 8).Value;
        Bits(expected, new AttributeState(d.Program).Get(read.RootSlot));
    }

    [Theory]
    [InlineData("modifier")] [InlineData("formula")] [InlineData("lower")] [InlineData("upper")]
    public void Cycle_locations_respect_each_original_dependency_order(string kind)
    {
        var f = new GraphFixture();
        f.Attribute(1, 0, lower: kind == "lower" ? 2 : null, upper: kind == "upper" ? 2 : null);
        f.Attribute(2, 0); f.Attribute(3, 0);
        f.Modifier("loop2", 2, 2, 2); f.Modifier("loop3", 3, 3, 2);
        if (kind == "modifier")
        {
            f.Modifier("z", 3, 1, 2); f.Modifier("a", 2, 1, 2);
        }
        if (kind == "formula") f.Modifier("formula", 1, 1, 2, Binary("add", Reference(2), Reference(3)));
        var d = DogmaProgramCompiler.CompileConditionalPrefix(f.Input(), [], [Key(1)]).Value!;
        var actual = d.CreateUserCursor().TryRoot(0);
        var old = DogmaProgramCompiler.CompilePrefix(f.Input(), [Key(1)]);
        Assert.Equal(GraphError.UnsupportedCycle, actual.Error);
        Assert.Equal(Key(2).ToString(), actual.Location);
        Assert.Equal(old.Location, actual.Location);
        Assert.Empty(actual.DependencyPostOrderSlots);
    }
}
