using System.Text.Json;
using NEngine.Data;
using NEngine.Host;
using NEngine.Host.Fitting;
using NEngine.Mcp;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FittingOutputJsonTests
{
    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(0x0010000000000000L)]
    [InlineData(0x3e5fffffffffffffL)]
    [InlineData(0x3e60000000000000L)]
    [InlineData(0x3e60000000000001L)]
    [InlineData(0x7fefffffffffffffL)]
    public void FiniteNumbersKeepEveryBitAndOtherTokenTypes(long bits)
    {
        foreach (var value in new[] { BitConverter.Int64BitsToDouble(bits), -BitConverter.Int64BitsToDouble(bits) })
        {
            var json = FittingOutputJson.Element(new { value = (double?)value, legacy = 0.1,
                seed = ulong.MaxValue, no = (double?)null });
            Assert.Equal(BitConverter.DoubleToInt64Bits(value),
                BitConverter.DoubleToInt64Bits(json.GetProperty("value").GetDouble()));
            Assert.Equal("0.1", json.GetProperty("legacy").GetRawText());
            Assert.Equal(ulong.MaxValue, json.GetProperty("seed").GetUInt64());
            Assert.Equal(JsonValueKind.Null, json.GetProperty("no").ValueKind);
            Assert.Equal(json.GetRawText(), FittingOutputJson.Element(json).GetRawText());
            Assert.Equal(JsonSerializer.Serialize(value), JsonSerializer.Serialize(value, FitEvalContract.Json));
        }
    }

    [Fact]
    public async Task StaticHostAndBothMcpPayloadsPreserveFinalValues()
    {
        foreach (var invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Assert.Throws<ArgumentException>(() => FittingOutputJson.Element(invalid));
        // Isolated synthetic transport input, not an SDE/native reference or extra case credit.
        var value = BitConverter.Int64BitsToDouble(0x3e60000000000000);
        var data = StaticData.FromTables(new StaticTables { Groups = [new(1, 6, true, 0, 0)],
            Types = [new(1, 1, 6, true, 0, 1, 0, 0, 0, 0, 0, 0)], TypeAttributes = [new(37, value)],
            Attributes = [new(37, 0, false, true, -1, -1, -1, 0, 0)] });
        var session = new FittingSession(data);
        const string request = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"catalog.type\",\"params\":{\"typeId\":1}}";
        using var host = JsonDocument.Parse(new FittingRpcServer(session).ProcessLine(request)!);
        Assert.Equal(0x3e60000000000000L,
            BitConverter.DoubleToInt64Bits(host.RootElement.GetProperty("result").GetProperty("attributes")
                .GetProperty("37").GetDouble()));
        using var input = new StringReader("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\"}\n"
            + "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"catalog.type\","
            + "\"arguments\":{\"typeId\":1}}}\n");
        using var output = new StringWriter();
        await new McpServer(session).RunAsync(input, output, TestContext.Current.CancellationToken);
        using var reply = JsonDocument.Parse(output.ToString().Split('\n')[1]);
        var result = reply.RootElement.GetProperty("result");
        using var text = JsonDocument.Parse(result.GetProperty("content")[0].GetProperty("text").GetString()!);
        foreach (var payload in new[] { result.GetProperty("structuredContent"), text.RootElement })
            Assert.Equal(0x3e60000000000000L,
                BitConverter.DoubleToInt64Bits(payload.GetProperty("attributes").GetProperty("37").GetDouble()));
    }
}
