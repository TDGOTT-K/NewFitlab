using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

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
    public static IEnumerable<object[]> StrictCases() => Sources().Select(s => new object[] { s.Version, s.Index });
    public static IEnumerable<object[]> MetadataCases()
    {
        foreach (var (version, index) in Sources())
            foreach (var corruption in new[] { "default", "category", "duration", "compatibility", "launcherMapping",
                "selfMapping" }.Where(c => c != "selfMapping" || version is MissileApplication.RapidVersion
                    or MissileApplication.RapidAutoTargetingLightVersion
                    or MissileApplication.RapidAutoTargetingHeavyVersion))
                yield return [corruption, version, index];
    }

    internal static JsonNode Fixture(string version = MissileApplication.RocketVersion)
        => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            $"tests/fixtures/{version}/pyfa.json")))!;
    internal static MissileApplicationRequest Request(JsonNode sample, JsonNode? target = null,
        string version = MissileApplication.RocketVersion)
        => new(version, sample["fit"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!,
            "high:0", (target ?? sample["targets"]![0]!["target"])!
                .Deserialize<MissileApplicationTargetRequest>(FitEvalContract.Json)!);

    private static void Channels(JsonNode expected, MissileDamageChannels actual)
    {
        Near((double)expected["em"]!, actual.Em); Near((double)expected["explosive"]!, actual.Explosive);
        Near((double)expected["kinetic"]!, actual.Kinetic); Near((double)expected["thermal"]!, actual.Thermal);
        Near((double)expected["total"]!, actual.Total);
    }
    private static void Near(double expected, double actual)
        => Assert.True(Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)),
            $"Expected {expected:R}, actual {actual:R}");
}
