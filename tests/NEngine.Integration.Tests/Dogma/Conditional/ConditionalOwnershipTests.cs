using System.Collections;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.Dogma.Segmented.SegmentedChecks;

namespace NEngine.Integration.Tests.Dogma.Conditional;

public sealed class ConditionalOwnershipTests
{
    [Fact]
    public void Single_validation_and_single_owned_program_serve_duplicate_overlapping_candidates()
    {
        var f = Chain();
        var graph = f.Input();
        var definitions = new Counted<AttributeDefinition>(graph.Definitions);
        var items = new Counted<AttributeItem>(graph.Items);
        var modifiers = new Counted<AttributeModifier>(graph.Modifiers);
        var q = new Counted<AttributeKey>([Key(1), Key(129), Key(1)]);
        var u = new Counted<AttributeKey>([Key(1), Key(129)]);
        var d = DogmaProgramCompiler.CompileConditionalPrefix(graph with
        {
            Definitions = definitions, Items = items, Modifiers = modifiers,
        }, q, u).Value!;
        Assert.Equal(258, definitions.Reads);
        Assert.Equal(1, items.Reads);
        Assert.Equal(128, modifiers.Reads);
        Assert.Equal(3, q.Reads);
        Assert.Equal(2, u.Reads);
        var program = d.Program;
        var first = d.CreateQualificationCursor();
        var second = d.CreateQualificationCursor();
        var user = d.CreateUserCursor();
        var leaf = first.TryRoot(0);
        Assert.True(leaf.Succeeded);
        var deep = first.TryRoot(1);
        Assert.True(deep.Succeeded);
        Assert.Equal(128, deep.DependencyPostOrderSlots.Count);
        Assert.Empty(first.TryRoot(2).DependencyPostOrderSlots);
        Assert.Equal(GraphError.UnsupportedQueryDepth, second.TryRoot(1).Error);
        Assert.Equal(GraphError.UnsupportedQueryDepth, user.TryRoot(1).Error);
        Assert.Equal(leaf.RootSlot, user.TryRoot(0).RootSlot);
        Assert.Equal(deep.RootSlot, user.TryRoot(1).RootSlot);
        Assert.Same(program, d.Program);
        Assert.Equal(258, definitions.Reads);
        Assert.Equal(1, items.Reads);
        Assert.Equal(128, modifiers.Reads);
        Assert.Equal(3, q.Reads);
        Assert.Equal(2, u.Reads);
        AssertClosed(d.QualificationCandidates, Key(999));
        AssertClosed(d.UserCandidates, Key(999));
        AssertClosed(deep.DependencyPostOrderSlots, 999);
        Assert.Equal(128, deep.DependencyPostOrderSlots.Distinct().Count());
    }

    [Fact]
    public void Mutable_dtos_roots_and_formula_arguments_cannot_change_layout_or_traversal()
    {
        var definitions = new[] { new AttributeDefinition(1, 1, true), new AttributeDefinition(2, 2, true),
            new AttributeDefinition(3, 0, true) };
        var values = new Dictionary<int, double> { [1] = 4 };
        var arguments = new List<AttributeFormula> { new(FormulaOp.Slot, Reference: Key(2)),
            new(FormulaOp.Slot, Reference: Key(1)) };
        var modifiers = new List<AttributeModifier>
        {
            new("formula", Key(3), Key(3), ModifierOperation.ModAdd,
                Formula: new(FormulaOp.Add, Arguments: arguments)),
        };
        var items = new List<AttributeItem> { new("ship", values) };
        var graph = new AttributeGraph(definitions, items, modifiers);
        AttributeKey[] q = [Key(3), Key(1), Key(3)];
        AttributeKey[] u = [Key(3)];
        var d = DogmaProgramCompiler.CompileConditionalPrefix(graph, q, u).Value!;
        var state = new AttributeState(d.Program);
        var expected = DogmaProgramCompiler.Compile(graph, [Key(3)]).Value!;
        values[1] = 999;
        arguments.Reverse(); arguments.Add(new(FormulaOp.Slot, Reference: Key(999)));
        definitions[0] = new(1, -999, true, 999);
        q[0] = Key(999); u[0] = Key(999);
        items.Clear(); modifiers.Clear();
        var actual = d.CreateQualificationCursor().TryRoot(0);
        Assert.True(actual.Succeeded);
        Assert.Equal(new[] { 2, 1, 3 }, actual.DependencyPostOrderSlots.Select(s => d.Key(s).Attribute));
        Assert.Equal(Key(3), d.QualificationCandidates[0]);
        Assert.Equal(Key(3), d.UserCandidates[0]);
        Bits(6, state.Get(actual.RootSlot));
        Bits(expected.CreateState().Get(expected.RootSlot(0)), new AttributeState(d.Program).Get(actual.RootSlot));
        Assert.Equal(3, d.Program.SlotCount);
    }

    [Fact]
    public void Candidate_reordering_and_input_reordering_keep_stable_physical_slot_ids()
    {
        var f = Chain();
        var graph = f.Input();
        var a = DogmaProgramCompiler.CompileConditionalPrefix(graph, [Key(129), Key(1)], [Key(1)]).Value!;
        var b = DogmaProgramCompiler.CompileConditionalPrefix(graph with
        {
            Definitions = graph.Definitions.Reverse().ToArray(),
            Modifiers = graph.Modifiers.Reverse().ToArray(),
        }, [Key(1)], [Key(129), Key(1), Key(129)]).Value!;
        for (var i = 0; i < 129; i++) Assert.Equal(a.Key(i), b.Key(i));
        var baseline = DogmaProgramCompiler.CompilePrefix(graph, [Key(1), Key(129)]).Value!;
        var actualState = new AttributeState(a.Program);
        var baselineState = baseline.CreateState();
        for (var i = 0; i < 129; i++)
        {
            Assert.Equal(baseline.Key(i), a.Key(i));
            Assert.Equal(baselineState.FaultOf(i), actualState.FaultOf(i));
            Bits(baselineState.Get(i), actualState.Get(i));
        }
        Assert.Equal(new[] { Key(129), Key(1) }, a.QualificationCandidates);
        Assert.Equal(new[] { Key(129), Key(1), Key(129) }, b.UserCandidates);
    }

    private static void AssertClosed<T>(IReadOnlyList<T> values, T replacement)
    {
        var exposed = Assert.IsAssignableFrom<IList<T>>(values);
        Assert.True(exposed.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => exposed[0] = replacement);
    }

    private sealed class Counted<T>(IReadOnlyList<T> inner) : IReadOnlyList<T>
    {
        internal int Reads { get; private set; }
        public int Count => inner.Count;
        public T this[int index] { get { Reads++; return inner[index]; } }
        public IEnumerator<T> GetEnumerator()
        {
            for (var i = 0; i < Count; i++) yield return this[i];
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
