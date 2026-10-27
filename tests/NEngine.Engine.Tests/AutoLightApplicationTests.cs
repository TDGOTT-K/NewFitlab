using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AutoLightApplicationTests
{
    public static IEnumerable<object[]> InvalidTargets()
    {
        foreach (var version in new[] { MissileApplication.AutoTargetingLightVersion,
            MissileApplication.AutoTargetingHeavyVersion, MissileApplication.AutoTargetingCruiseVersion,
            MissileApplication.RapidAutoTargetingLightVersion, MissileApplication.RapidAutoTargetingHeavyVersion })
            foreach (var (signature, speed) in new[] { (double.NaN, 0d), (double.PositiveInfinity, 0d),
                (40d, double.PositiveInfinity), (40d, double.NaN), (40d, -1d) })
                yield return [version, signature, speed];
    }

    [Theory]
    [MemberData(nameof(InvalidTargets))]
    public void NonfiniteOrNegativeTargetsCannotReachTheProducer(string version, double signature, double speed)
    {
        var request = RocketApplicationTests.Request(
            RocketApplicationTests.Fixture(version)["samples"]![0]!, version: version)
            with { Target = new(signature, speed) };
        Assert.Equal(-32602, Assert.Throws<RpcFault>(() => new MissileApplication(new(Shared.Data))
            .Project(request)).Code);
    }

    public static IEnumerable<object[]> MetadataCases()
    {
        foreach (var version in new[] { MissileApplication.AutoTargetingLightVersion,
            MissileApplication.AutoTargetingHeavyVersion, MissileApplication.AutoTargetingCruiseVersion,
            MissileApplication.RapidAutoTargetingLightVersion, MissileApplication.RapidAutoTargetingHeavyVersion })
            foreach (var corruption in new[] { "default", "category", "duration", "discharge", "range", "falloff" })
                yield return [version, corruption];
    }

    [Theory]
    [MemberData(nameof(MetadataCases))]
    public void AutoTargetingRequiresItsOwnActiveChargeEffectNotOrdinaryTargetEffect(string version, string corruption)
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        var request = RocketApplicationTests.Request(
            RocketApplicationTests.Fixture(version)["samples"]![0]!, version: version);
        var charge = Shared.Data.Type(request.Fit.Modules[0].ChargeTypeId!.Value);
        if (corruption == "default")
            for (var i = charge.EffectStart; i < charge.EffectStart + charge.EffectCount; i++)
                tables.TypeEffects[i] = new(9, true);
        for (var i = 0; i < tables.Effects.Length; i++)
            if (tables.Effects[i].EffectId == 104)
                tables.Effects[i] = corruption switch
                {
                    "category" => tables.Effects[i] with { Category = EffectCategory.Target },
                    "duration" => tables.Effects[i] with { DurationAttributeId = 51 },
                    "discharge" => tables.Effects[i] with { DischargeAttributeId = 6 },
                    "range" => tables.Effects[i] with { RangeAttributeId = 54 },
                    "falloff" => tables.Effects[i] with { FalloffAttributeId = 158 },
                    _ => tables.Effects[i],
                };
        // Isolated synthetic metadata: real physical module/charge compatibility remains intact.
        var response = new MissileApplication(new(StaticData.FromTables(tables))).Project(request);
        Assert.Equal("unsupported", response.Status);
        Assert.Equal("unsupportedSourceFamily", response.Reason); Assert.Null(response.Values);
    }
}
