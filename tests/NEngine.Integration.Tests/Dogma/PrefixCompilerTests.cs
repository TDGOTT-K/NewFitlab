using System.Collections;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Dogma;

public sealed class PrefixCompilerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unsupported_root_rolls_back_partial_dependencies_and_preserves_prefix(bool first)
    {
        var graph = Graph(4, [Edge("a", 1, 2), Edge("b", 3, 2), Edge("c", 3, 3)]);
        AttributeKey[] roots = first ? [Key(2), Key(0)] : [Key(0), Key(2), Key(1)];
        var result = DogmaProgramCompiler.CompilePrefix(graph, roots);
        Assert.Equal(GraphError.UnsupportedCycle, result.Error);
        Assert.Equal(first ? 0 : 1, result.StoppedRootIndex);
        Assert.NotNull(result.Value);
        Assert.Equal(first ? 0 : 1, result.Value.RootCount);
        Assert.False(result.Value.TrySlot(Key(1), out _));
        Assert.False(result.Value.TrySlot(Key(2), out _));
        var expected = DogmaProgramCompiler.Compile(graph, roots.Take(first ? 0 : 1).ToArray()).Value!;
        Assert.Equal(expected.Program.SlotCount, result.Value.Program.SlotCount);
        if (!first) Assert.Equal(0, result.Value.CreateState().Get(result.Value.RootSlot(0)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Prior_root_dependency_cache_preserves_frozen_depth_semantics(bool warm)
    {
        var graph = Graph(129, Enumerable.Range(0, 128).Select(i => Edge("e" + i, i + 1, i)).ToArray());
        AttributeKey[] roots = warm ? [Key(1), Key(0)] : [Key(0)];
        var prefix = DogmaProgramCompiler.CompilePrefix(graph, roots);
        var whole = DogmaProgramCompiler.Compile(graph, roots);
        Assert.Equal(whole.Error, prefix.Error);
        Assert.Equal(warm ? -1 : 0, prefix.StoppedRootIndex);
        if (warm)
        {
            var a = prefix.Value!.CreateState(); var b = whole.Value!.CreateState();
            for (var i = 0; i < roots.Length; i++)
                Assert.Equal(BitConverter.DoubleToInt64Bits(b.Get(whole.Value.RootSlot(i))),
                    BitConverter.DoubleToInt64Bits(a.Get(prefix.Value.RootSlot(i))));
        }
    }

    [Fact]
    public void Full_graph_structure_is_validated_even_with_no_readable_roots()
    {
        var result = DogmaProgramCompiler.CompilePrefix(Graph(1, [Edge("bad", 2, 0)]), []);
        Assert.Null(result.Value);
        Assert.Equal(GraphError.ModifierReference, result.Error);
    }

    [Fact]
    public void Many_roots_do_not_repeat_full_graph_enumeration()
    {
        var original = Graph(128, []);
        var items = new Counted<AttributeItem>(original.Items);
        var graph = original with { Items = items };
        var result = DogmaProgramCompiler.CompilePrefix(graph, Enumerable.Range(0, 128).Select(Key).ToArray());
        Assert.Equal(GraphError.None, result.Error);
        Assert.Equal(128, result.Value!.RootCount);
        Assert.Equal(1, items.Reads);
    }

    private static AttributeKey Key(int attribute) => new("item", attribute);
    private static AttributeModifier Edge(string id, int from, int to) =>
        new(id, Key(from), Key(to), ModifierOperation.ModAdd);
    private static AttributeGraph Graph(int count, AttributeModifier[] edges) =>
        new(Enumerable.Range(0, count).Select(i => new AttributeDefinition(i, 0, true)).ToArray(),
            [new("item", Enumerable.Range(0, count).ToDictionary(i => i, i => (double)i))], edges);

    private sealed class Counted<T>(IReadOnlyList<T> inner) : IReadOnlyList<T>
    {
        public int Reads { get; private set; }
        public int Count => inner.Count;
        public T this[int index] { get { Reads++; return inner[index]; } }
        public IEnumerator<T> GetEnumerator()
        {
            for (var i = 0; i < Count; i++) yield return this[i];
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
