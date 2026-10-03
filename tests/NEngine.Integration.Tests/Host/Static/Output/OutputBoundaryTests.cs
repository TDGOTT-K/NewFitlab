using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Output;

public sealed class OutputBoundaryTests
{
    [Fact]
    public void DuplicateRecordSourcesRemainCompleteAndOrdered()
    {
        var files = NativeGraphFixture.Files();
        var main = StaticDataFixture.MainPath("typeDogma");
        var second = files.Content.Keys.First(p => p.EndsWith("/typeDogma.jsonl", StringComparison.Ordinal)
            && p != main);
        files.Content[second] = files.Content[main].ToArray();
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            [new("module.gun2", 9000)], [new("ship", 37)], fixture.Store);
        var source = result.InstanceAdmission.Plan!.Instances.Single(i => i.Id == "ship").Attributes[37].Source;
        Assert.Equal(2, source.Sources.Count);
        Assert.NotEqual(source.Sources[0].File.Path, source.Sources[1].File.Path);
        using var json = OutputAssertions.Check(result);
        var ship = json.RootElement.GetProperty("instancePlan").GetProperty("instances")[1];
        var attribute = ship.GetProperty("attributes").EnumerateArray()
            .Single(a => a.GetProperty("attributeId").GetInt32() == 37);
        Assert.Equal(2, attribute.GetProperty("source").GetProperty("sources").GetArrayLength());
    }

    [Fact]
    public void BoundsFaultRetainsMetadataAndOriginalFault()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.SetAttributes(files, 10, (117, 2), (118, 1));
        NativeGraphFixture.Definitions(files, rows =>
        {
            var definition = rows.Single(r => r["_key"]!.GetValue<int>() == 37);
            definition["minAttributeID"] = 117; definition["maxAttributeID"] = 118;
        });
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            [], [new("pilot", 458), new("ship", 37), new("ship", 114)], fixture.Store);
        Assert.Equal(AttributeFault.BoundRange, result.Evaluation!.Results[1].Fault);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Evaluation.Results[2].Status);
        using var json = OutputAssertions.Check(result);
    }

    [Fact]
    public void EarlierFaultHidesLaterUnsupportedButRetainsItsIndex()
    {
        var files = NativeGraphFixture.Files(5, 0);
        InstanceFixture.Rows(files, "dogmaEffects", EffectFixture.Effect(101, []),
            EffectFixture.Effect(9000, [EffectFixture.Modifier(function: "ItemModifier", from: 114, operation: 5)]),
            EffectFixture.Effect(9001, [EffectFixture.Modifier(function: "ItemModifier", from: 116,
                target: 116, operation: 2)]));
        NativeGraphFixture.SetAttributes(files, 10, (116, 1));
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            [new("module.gun2", 9000), new("ship", 9001)],
            [new("pilot", 458), new("ship", 37), new("ship", 116), new("ship", 114)], fixture.Store);
        Assert.Equal(1, result.Evaluation!.FirstFaultIndex); Assert.Equal(2, result.Evaluation.UnsupportedQueryIndex);
        Assert.Equal(AttributeFault.DivideByZero, result.Evaluation.Results[1].Fault);
        Assert.All(result.Evaluation.Results.Skip(2), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
        using var json = OutputAssertions.Check(result);
    }

    [Fact]
    public void UnsupportedDepthRetainsSuccessfulPrefixAndUnevaluatedSuffix()
    {
        var files = NativeGraphFixture.Files(modifiers: Enumerable.Range(5000, 129).Select(id =>
            EffectFixture.Modifier(function: "ItemModifier", from: id + 1, target: id, operation: 2)).ToArray());
        NativeGraphFixture.Definitions(files, rows =>
            rows.AddRange(Enumerable.Range(5000, 130).Select(id => InstanceFixture.Attribute(id))));
        NativeGraphFixture.SetAttributes(files, 10, Enumerable.Range(5000, 130).Select(id => (id, 1.0)).ToArray());
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            [new("ship", 9000)], [new("pilot", 458), new("ship", 5000), new("ship", 114)], fixture.Store);
        Assert.Equal(1, result.Evaluation!.UnsupportedQueryIndex);
        Assert.Equal(StaticQueryStatus.UnsupportedQueryDepth, result.Evaluation.Results[1].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Evaluation.Results[2].Status);
        using var json = OutputAssertions.Check(result);
    }

    [Fact]
    public void EmptyMountedPayloadAndUnsupportedConsumerKeepTheirExactSemanticStates()
    {
        foreach (var empty in new[] { true, false })
        {
            var files = EffectFixture.Control(6110,
                [EffectFixture.Modifier(function: "LocationRequiredSkillModifier", skill: 3319)]);
            NativeGraphFixture.SetAttributes(files, 10, (547, 10));
            if (!empty)
            {
                var launcher = InstanceFixture.Dogma(20, (182, 3319), (277, 1));
                InstanceFixture.Rows(files, "typeDogma", InstanceFixture.Dogma(1373,
                    (192, 2), (1267, 10), (1277, 0.5), (458, 20000)), InstanceFixture.Dogma(10, (547, 10)),
                    launcher, InstanceFixture.Dogma(30, (182, 3319), (277, 1), (281, 0), (37, 1)));
            }
            var request = EffectFixture.Request(charges: !empty);
            using var fixture = new EffectFixture(files, request);
            EveNativeEffectSelection[] selections = [new("ship", 6110)];
            var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(request), selections,
                [new("pilot", 458)], empty ? fixture.Store : null);
            var binding = Assert.Single(result.GraphAdmission!.SemanticBindings);
            if (empty)
            {
                Assert.Equal(EveSemanticBindingState.ResolvedNoMountedPayload, binding.BindingState);
                Assert.Equal(EveSemanticConsumerState.ConventionalMissileAttributeConsumer, binding.ConsumerState);
                Assert.Empty(binding.TargetIds);
            }
            else
            {
                Assert.Equal(EveSemanticConsumerState.UnsupportedLauncherConsumer, binding.ConsumerState);
                Assert.Equal(EveSemanticExecutionState.NotEvaluated, binding.ExecutionState);
                var frozen = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, selections,
                    "DOGMA_PAYLOAD_CONSUMER_UNSUPPORTED");
                NativeGraphOracle.CompareBindings(frozen.Bindings, result.GraphAdmission.SemanticBindings);
            }
            using var json = OutputAssertions.Check(result);
        }
    }
}
