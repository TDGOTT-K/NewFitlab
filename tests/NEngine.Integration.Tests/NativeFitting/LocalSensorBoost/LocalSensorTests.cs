using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.LocalSensorBoost;

public sealed class LocalSensorTests
{
    [Theory]
    [InlineData(1973)] [InlineData(1952)]
    public void Active_unloaded_sensor_preserves_public_roots_and_six_native_edges(int type)
    {
        var f = new LocalSensorFixture(type); var (reference, actual, plan, queries) = LocalSensorComparisons.Run(f);
        LocalSensorComparisons.AssertSources(f.Plan); Assert.NotNull(plan); Assert.Equal(0, actual.SkillDiagnostics.Count);
        Assert.Equal(queries.Sum(q => q.Queries.Count), reference.Snapshot!.EvaluationKeys.Count);
        Assert.All(queries, q => Assert.Same(f.Plan, q.InstancePlan));
    }

    [Theory]
    [InlineData(1973)] [InlineData(1952)]
    public void Inactive_valid_sensor_validates_then_has_no_edges(int type)
    {
        var f = new LocalSensorFixture(type, active: false); var (_, actual, plan, _) = LocalSensorComparisons.Run(f);
        Assert.Null(plan); Assert.Null(actual.Error);
        Assert.Equal(EveOrdinaryEffectState.InactiveState,
            Assert.Single(actual.Coverage, c => c.EffectId == 2670).State);
    }

    [Fact]
    public void Invalid_metadata_fails_before_inactive_gate_with_no_plan()
    {
        var f = new LocalSensorFixture(active: false); f.Files.Content[StaticDataFixture.MainPath("dogmaEffects")]
            = StaticDataFixture.Lines(f.Files.Content[StaticDataFixture.MainPath("dogmaEffects")]).Select(line =>
            {
                var row = JsonNode.Parse(line)!.AsObject(); if (row["_key"]!.GetValue<int>() == 2670)
                    row["name"] = "wrong-sensor-name"; return row.ToJsonString();
            }).Aggregate((a, b) => a + "\n" + b + "\n") is var raw
                ? System.Text.Encoding.UTF8.GetBytes(raw) : [];
        f.Admit(); var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        Assert.Null(actual.Plan); Assert.Equal("EVE_LOCAL_SENSOR_METADATA", actual.Error!.Code);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, Assert.Single(actual.Coverage, c => c.EffectId == 2670).State);
    }

    [Fact]
    public void Script_loaded_sensor_keeps_existing_charge_capability_refusal()
    {
        var f = new LocalSensorFixture(script: 29009); f.Admit();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        Assert.Null(actual.Plan); Assert.Equal("ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", actual.Error!.Code);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Host_scope6_matches_public_roots_for_active_and_inactive(bool explain)
    {
        var f = new LocalSensorFixture(active: true); f.Admit(); var reference = f.Observe();
        var roots = reference.Snapshot!.EvaluationKeys.Select(NEngine.Integration.Tests.NativeFitting.Reference.FrozenFitReference.Root).ToArray();
        var service = new EveNativeStaticService(f.Data);
        var result = explain ? service.ExplainOrdinaryInitialEvaluation(f.Input, roots.Chunk(256).First())
            : service.EvaluateOrdinary(f.Input, roots.Chunk(256).First());
        Assert.Equal(EveNativeStaticState.Evaluated, result.State);
        Assert.NotNull(result.Qualification); Assert.Null(result.Qualification!.Failure);
    }
}
