using System.Collections;
using NEngine.Dogma;
using Xunit;
using static NEngine.Integration.Tests.Dogma.Segmented.SegmentedChecks;

namespace NEngine.Integration.Tests.Dogma.Segmented;

public sealed class SegmentedOwnershipTests
{
    [Fact]
    public void Duplicate_qualifications_and_overlapping_users_share_slots_without_owning_input_lists()
    {
        var f = Chain();
        var graph = f.Input();
        AttributeKey[] q = [Key(1), Key(129), Key(1)];
        AttributeKey[] u = [Key(1), Key(129)];
        var result = DogmaProgramCompiler.CompileSegmentedPrefix(graph, q, u);
        var reversed = DogmaProgramCompiler.CompileSegmentedPrefix(graph with
        {
            Definitions = graph.Definitions.Reverse().ToArray(),
            Modifiers = graph.Modifiers.Reverse().ToArray(),
        }, q, u);
        Assert.Equal(GraphError.None, result.Error);
        var compiled = result.Value!;
        Assert.Equal(129, compiled.Program.SlotCount);
        Assert.Equal(new[] { compiled.RootSlot(0), compiled.RootSlot(1), compiled.RootSlot(0) },
            result.QualificationRootSlots);
        Assert.Equal(result.QualificationRootSlots, reversed.QualificationRootSlots);
        for (var i = 0; i < 129; i++) Assert.Equal(compiled.Key(i), reversed.Value!.Key(i));
        q[0] = Key(999); u[0] = Key(999);
        ((AttributeDefinition[])graph.Definitions)[0] = new(1, 999, true);
        Assert.Equal(Key(1), compiled.Key(result.QualificationRootSlots[0]));
        Assert.Equal(Key(1), compiled.RootKey(0));
        var exposed = Assert.IsAssignableFrom<IList<int>>(result.QualificationRootSlots);
        Assert.True(exposed.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => exposed[0] = 999);
        Check(f, result);
        Check(f, reversed);
    }

    [Fact]
    public void Entire_graph_is_read_once_regardless_of_segment_root_counts()
    {
        var f = Chain();
        var graph = f.Input();
        var definitions = new Counted<AttributeDefinition>(graph.Definitions);
        var items = new Counted<AttributeItem>(graph.Items);
        var modifiers = new Counted<AttributeModifier>(graph.Modifiers);
        var roots = Enumerable.Range(1, 129).Select(Key).ToArray();
        var result = DogmaProgramCompiler.CompileSegmentedPrefix(
            graph with { Definitions = definitions, Items = items, Modifiers = modifiers }, roots, roots);
        Assert.Equal(GraphError.None, result.Error);
        Assert.Equal(258, definitions.Reads); // Existing validation has two definition passes, once per graph.
        Assert.Equal(1, items.Reads);
        Assert.Equal(128, modifiers.Reads);
        Assert.Equal(129, result.QualificationRootSlots.Count);
        Assert.Equal(129, result.Value!.RootCount);
        Check(f, result);
    }

    [Fact]
    public void First_unsupported_qualification_never_touches_user_list()
    {
        var f = Chain();
        var users = new Counted<AttributeKey>([Key(1), Key(999)]);
        var result = DogmaProgramCompiler.CompileSegmentedPrefix(f.Input(), [Key(129)], users);
        Assert.Equal(GraphError.UnsupportedQueryDepth, result.Error);
        Assert.Equal(GraphRootSegment.Qualification, result.StoppedSegment);
        Assert.Equal(0, result.StoppedRootIndex);
        Assert.Empty(result.QualificationRootSlots);
        Assert.Equal(0, result.Value!.RootCount);
        Assert.Equal(0, users.Reads);
        Assert.Equal(0, users.CountReads);
        Check(f, result);
    }

    private sealed class Counted<T>(IReadOnlyList<T> inner) : IReadOnlyList<T>
    {
        public int Reads { get; private set; }
        public int CountReads { get; private set; }
        public int Count { get { CountReads++; return inner.Count; } }
        public T this[int index] { get { Reads++; return inner[index]; } }
        public IEnumerator<T> GetEnumerator()
        {
            for (var i = 0; i < Count; i++) yield return this[i];
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
