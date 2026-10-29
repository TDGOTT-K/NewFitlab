using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class RocketApplicationTests
{
    public static IEnumerable<object[]> StrictCases() => Sources().Select(s => new object[] { s.Version, s.Index });
    [Theory]
    [MemberData(nameof(StrictCases))]
    public void StrictBoundaryPreservesChargeIssuesAndRejectsBadTargetsAndUnknownFields(string version, int sampleIndex)
    {
        var good = JsonSerializer.SerializeToNode(Request(Fixture(version)["samples"]![sampleIndex]!, version: version),
            FitEvalContract.Json)!;
        var invalid = new List<string> { "{}", "null",
            good.ToJsonString().Replace("\"target\":", "\"target\":null,\"target\":") };
        foreach (var property in new[] { "schemaVersion", "fit", "target", "modulePath" })
        {
            var bad = good.DeepClone(); bad.AsObject().Remove(property); invalid.Add(bad.ToJsonString());
        }
        foreach (var (key, value) in new[] { ("signatureRadiusMeters", 0d), ("speedMetersPerSecond", -1d) })
        {
            var bad = good.DeepClone(); bad["target"]![key] = value; invalid.Add(bad.ToJsonString());
        }
        var extra = good.DeepClone(); extra["target"]!["distanceMeters"] = 1; invalid.Add(extra.ToJsonString());
        var unknown = good.DeepClone(); unknown["fit"]!["modules"]![0]!["chargeTypeId"] = int.MaxValue;
        invalid.Add(unknown.ToJsonString());
        var server = new FittingRpcServer(new(Shared.Data));
        foreach (var input in invalid)
        {
            var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"fit.missileApplication\",\"params\":" + input + "}")!)!;
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
        }
        var badCharges = new[] { 210, 24471, 24511, 2679, 2811, 2801 };
        if (version is MissileApplication.AdvancedLightVersion or MissileApplication.AutoTargetingLightVersion
            or MissileApplication.RapidAutoTargetingLightVersion
            || (version == MissileApplication.RapidVersion && sampleIndex == 0)) badCharges[0] = 209;
        foreach (var charge in badCharges)
        {
            var bad = good.DeepClone(); bad["fit"]!["modules"]![0]!["chargeTypeId"] = charge;
            var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"fit.missileApplication\",\"params\":" + bad.ToJsonString() + "}")!)!;
            Assert.Null(reply["error"]);
            var actual = reply["result"]!;
            Assert.Equal("unavailable", (string?)actual["status"]);
            Assert.Equal("unloadedSource", (string?)actual["reason"]); Assert.Null(actual["values"]);
            Assert.Contains(actual["issues"]!.AsArray(), issue => (string?)issue!["code"] == "CHARGE_GROUP_MISMATCH");
        }
    }
}
