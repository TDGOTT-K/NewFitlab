using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph.Explanation;

public sealed class ExplanationUnsupportedTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void UnsupportedCycleRetainsIndexAndEarlierFaultMasksItsStatus(bool faultFirst)
    {
        var files = NativeGraphFixture.Files(modifiers:
        [EffectFixture.Modifier(function: "ItemModifier", operation: 5, from: 114, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", operation: 2, from: 116, target: 116)]);
        NativeGraphFixture.SetAttributes(files, 20, (114, 0), (116, 1));
        NativeGraphFixture.SetAttributes(files, 10, (116, 1));
        using var fixture = new EffectFixture(files, EffectFixture.Request(false));
        StaticAttributeQuery[] roots = faultFirst
            ? [new("ship", 37), new("ship", 116), new("pilot", 192)]
            : [new("ship", 116), new("pilot", 192)];
        var query = NativeGraphFixture.Query(fixture, [new("ship", 9000)], roots);
        var frozen = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, query.Selections);
        Assert.All(frozen.Graph.Modifiers, edge =>
        { Assert.Equal("ship", edge.SourceId); Assert.Equal("ship", edge.TargetId); });
        Assert.Equal(new[] { (114, 37), (116, 116) },
            frozen.Graph.Modifiers.Select(edge => (edge.SourceAttribute, edge.TargetAttribute)));
        var explanation = ExplanationAssertions.Check(query, frozen.Graph, frozen.Bindings);
        Assert.Equal(faultFirst ? 1 : 0, explanation.Evaluation.UnsupportedQueryIndex);
        Assert.Equal(faultFirst ? StaticQueryStatus.NotEvaluated : StaticQueryStatus.UnsupportedCycle,
            explanation.Evaluation.Results[faultFirst ? 1 : 0].Status);
        Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(() => new DogmaEvaluator(frozen.Graph)
            .Evaluate("ship", 116)).Code);
        if (faultFirst)
        {
            Assert.Single(explanation.Reads); Assert.Equal(AttributeFault.DivideByZero,
                explanation.Reads[0].Result.Fault);
        }
        else { Assert.Empty(explanation.Reads); Assert.Empty(explanation.Events); Assert.Empty(explanation.Slots); }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void DepthDependsOnOrderedRootCacheAndExplanationKeepsThatContract(bool dependencyFirst)
    {
        const int first = 10000;
        var modifiers = Enumerable.Range(first + 1, 128).Select(id => EffectFixture.Modifier(
            domain: "shipID", function: "ItemModifier", operation: 2, from: id - 1, target: id)).ToArray();
        var files = NativeGraphFixture.Files(modifiers: modifiers);
        NativeGraphFixture.Definitions(files, d => d.AddRange(Enumerable.Range(first, 129)
            .Select(id => InstanceFixture.Attribute(id))));
        // Every source and target is on the same ship, producing a real 129-node declared dependency chain.
        NativeGraphFixture.SetAttributes(files, 10, Enumerable.Range(first, 129).Select(id => (id, 1.0)).ToArray());
        using var fixture = new EffectFixture(files, EffectFixture.Request(false));
        StaticAttributeQuery[] roots = dependencyFirst
            ? [new("ship", first), new("ship", first + 128)] : [new("ship", first + 128)];
        var query = NativeGraphFixture.Query(fixture, [new("ship", 9000)], roots);
        var explanation = EveNativeExplanationTests.Check(fixture, query);
        Assert.Equal(dependencyFirst ? -1 : 0, explanation.Evaluation.UnsupportedQueryIndex);
        var graph = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, query.Selections).Graph;
        var frozen = new DogmaEvaluator(graph);
        if (dependencyFirst)
        {
            frozen.Evaluate("ship", first);
            Assert.Equal(BitConverter.DoubleToInt64Bits(frozen.Evaluate("ship", first + 128).Value),
                explanation.Reads[1].Result.ValueBits);
            Assert.Equal(2, explanation.Reads.Count);
        }
        else
        {
            Assert.Equal(StaticQueryStatus.UnsupportedQueryDepth, explanation.Evaluation.Results[0].Status);
            Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(() =>
                frozen.Evaluate("ship", first + 128)).Code);
            Assert.Empty(explanation.Events); Assert.Empty(explanation.Reads);
        }
    }
}
