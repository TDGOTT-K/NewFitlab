using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AutoLightApplicationTests
{
    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(double.PositiveInfinity, 0)]
    [InlineData(40, double.PositiveInfinity)]
    [InlineData(40, double.NaN)]
    [InlineData(40, -1)]
    public void NonfiniteOrNegativeTargetsCannotReachTheProducer(double signature, double speed)
    {
        var request = RocketApplicationTests.Request(
            RocketApplicationTests.Fixture(MissileApplication.AutoTargetingLightVersion)["samples"]![0]!,
            version: MissileApplication.AutoTargetingLightVersion) with { Target = new(signature, speed) };
        Assert.Equal(-32602, Assert.Throws<RpcFault>(() => new MissileApplication(new(Shared.Data))
            .Project(request)).Code);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("category")]
    [InlineData("duration")]
    [InlineData("discharge")]
    [InlineData("range")]
    [InlineData("falloff")]
    public void AutoTargetingRequiresItsOwnActiveChargeEffectNotOrdinaryTargetEffect(string corruption)
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        var request = RocketApplicationTests.Request(
            RocketApplicationTests.Fixture(MissileApplication.AutoTargetingLightVersion)["samples"]![0]!,
            version: MissileApplication.AutoTargetingLightVersion);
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
