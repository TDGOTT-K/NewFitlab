using System.Text.Json;
using Xunit;

namespace NEngine.Integration.Tests.Boundary;

public sealed class BoundaryPayloadTests
{
    [Fact]
    public void Nested_numeric_payload_retains_signed_zero_and_nan_payload_bits()
    {
        var payload = new
        {
            Values = new[] { 0.0, BitConverter.Int64BitsToDouble(long.MinValue),
                BitConverter.Int64BitsToDouble(0x7ff8000000000001) },
            Sequence = long.MaxValue
        };
        using var document = JsonDocument.Parse(BoundaryExactJson.Serialize(payload));
        var values = document.RootElement.GetProperty("values").EnumerateArray()
            .Select(v => v.GetString()).ToArray();
        Assert.Equal(new[] { "0x0000000000000000", "0x8000000000000000", "0x7FF8000000000001" }, values);
        Assert.Equal(long.MaxValue, document.RootElement.GetProperty("sequence").GetInt64());
    }

    [Fact]
    public void Saved_numeric_cell_round_trip_retains_exact_bits()
    {
        var values = new[] { long.MinValue, 1L, 0x7ff8000000000001L, 0x3ff0000000000000L };
        foreach (var bits in values)
        {
            var cell = SnapshotCell.Number(BitConverter.Int64BitsToDouble(bits));
            var json = JsonSerializer.Serialize(cell, BoundaryFiles.Json);
            var restored = JsonSerializer.Deserialize<SnapshotCell>(json, BoundaryFiles.Json)!;
            Assert.Equal(bits, restored.Scalar().Bits);
        }
    }
}
