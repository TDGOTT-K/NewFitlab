using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.Fitting;

namespace NEngine.Engine.Tests;

public sealed partial class RocketApplicationTests
{
    private static readonly string[] versions = [MissileApplication.RocketVersion, MissileApplication.HeavyVersion,
        MissileApplication.HeavyAssaultVersion, MissileApplication.CruiseVersion, MissileApplication.TorpedoVersion,
        MissileApplication.RapidVersion, MissileApplication.AdvancedLightVersion,
        MissileApplication.AutoTargetingLightVersion, MissileApplication.AutoTargetingHeavyVersion,
        MissileApplication.AutoTargetingCruiseVersion, MissileApplication.RapidAutoTargetingLightVersion,
        MissileApplication.RapidAutoTargetingHeavyVersion];
    private static IEnumerable<(string Version, int Index)> Sources()
        => versions.SelectMany(v => (v == MissileApplication.RapidVersion ? new[] { 0, 6 } : new[] { 0 })
            .Select(index => (v, index)));
    internal static JsonNode Fixture(string version = MissileApplication.RocketVersion)
        => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            $"tests/fixtures/{version}/pyfa.json")))!;
    internal static MissileApplicationRequest Request(JsonNode sample, JsonNode? target = null,
        string version = MissileApplication.RocketVersion)
        => new(version, sample["fit"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!,
            "high:0", (target ?? sample["targets"]![0]!["target"])!
                .Deserialize<MissileApplicationTargetRequest>(FitEvalContract.Json)!);
}
