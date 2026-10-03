using NEngine.Integration.Tests.Combat.Support;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

public sealed class CombatCodecTests
{
    public static IEnumerable<object[]> Codecs() => typeof(CombatDefinition).Assembly.GetTypes()
        .Where(t => !t.IsAbstract && t.GetInterfaces().Any(IsCodec))
        .OrderBy(t => t.FullName, StringComparer.Ordinal).Select(t => new object[] { t.FullName! });

    [Theory]
    [MemberData(nameof(Codecs))]
    public void Every_row_leaf_affects_the_canonical_digest(string codecName)
    {
        var type = typeof(CombatDefinition).Assembly.GetType(codecName)!;
        var row = type.GetInterfaces().Single(IsCodec).GetGenericArguments()[0];
        var codec = Activator.CreateInstance(type, nonPublic: true)!;
        Assert.Empty(RowCodecProbe.MissingLeaves(codec, row));
    }

    [Fact]
    public void Every_combat_row_has_exactly_one_discoverable_codec()
    {
        var types = typeof(CombatDefinition).Assembly.GetTypes();
        var rows = types.Where(t => t.IsValueType && t.Name.EndsWith("Row", StringComparison.Ordinal)
            && t.Namespace!.StartsWith("NEngine.Rules.Eve.Combat", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(rows);
        foreach (var row in rows)
            Assert.Single(types, t => t.GetInterfaces().Contains(typeof(IRowCodec<>).MakeGenericType(row)));
    }

    [Fact]
    public void Probe_rejects_omitted_nested_fields_signed_zero_and_truncated_int64()
    {
        var missing = RowCodecProbe.MissingLeaves(new BrokenCodec(), typeof(ProbeRow));
        Assert.Contains(missing, m => m.StartsWith("Position.Y:", StringComparison.Ordinal));
        Assert.Contains(missing, m => m.StartsWith("Position.Z:", StringComparison.Ordinal));
        Assert.Contains(missing, m => m.StartsWith("Amount:", StringComparison.Ordinal));
        Assert.Contains(missing, m => m.StartsWith("Sequence:", StringComparison.Ordinal));
        Assert.DoesNotContain(missing, m => m.StartsWith("Position.X:", StringComparison.Ordinal));
    }

    private static bool IsCodec(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IRowCodec<>);
    private readonly record struct ProbeRow(Vec3 Position, double Amount, long Sequence);

    private sealed class BrokenCodec : IRowCodec<ProbeRow>
    {
        public void Write(StateWriter writer, in ProbeRow row)
        {
            writer.Double(row.Position.X); // Y/Z deliberately missing to prove the gate.
            writer.Double(row.Amount == 0 ? 0 : row.Amount); // Deliberately loses signed zero.
            writer.Int32((int)row.Sequence); // Deliberately loses the high bits.
        }
    }
}
