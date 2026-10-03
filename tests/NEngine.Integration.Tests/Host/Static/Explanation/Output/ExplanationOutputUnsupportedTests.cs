using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Explanation.Output;

public sealed class ExplanationOutputUnsupportedTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void UnsupportedCycleAndEarlierFaultDoNotInventReads(bool faultFirst)
    {
        var files = NativeGraphFixture.Files(modifiers:
        [EffectFixture.Modifier(function: "ItemModifier", operation: 5, from: 114, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", operation: 2, from: 116, target: 116)]);
        NativeGraphFixture.SetAttributes(files, 20, (114, 0), (116, 1));
        NativeGraphFixture.SetAttributes(files, 10, (116, 1));
        var request = EffectFixture.Request(false);
        using var fixture = new EffectFixture(files, request);
        StaticAttributeQuery[] roots = faultFirst
            ? [new("ship", 37), new("ship", 116), new("pilot", 192)] : [new("ship", 116), new("pilot", 192)];
        var explanation = OutputControl.Check(fixture, request, [new("ship", 9000)], roots).Explanation!;
        Assert.Equal(faultFirst ? 1 : 0, explanation.Evaluation.UnsupportedQueryIndex);
        Assert.Equal(faultFirst ? StaticQueryStatus.NotEvaluated : StaticQueryStatus.UnsupportedCycle,
            explanation.Evaluation.Results[faultFirst ? 1 : 0].Status);
        if (faultFirst) Assert.Equal(AttributeFault.DivideByZero, Assert.Single(explanation.Reads).Result.Fault);
        else { Assert.Empty(explanation.Reads); Assert.Empty(explanation.Events); Assert.Empty(explanation.Slots); }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void DepthAndOrderedCacheRetainOriginalRootContract(bool dependencyFirst)
    {
        const int first = 10000;
        var modifiers = Enumerable.Range(first + 1, 128).Select(id => EffectFixture.Modifier(
            domain: "shipID", function: "ItemModifier", operation: 2, from: id - 1, target: id)).ToArray();
        var files = NativeGraphFixture.Files(modifiers: modifiers);
        NativeGraphFixture.Definitions(files, d => d.AddRange(Enumerable.Range(first, 129)
            .Select(id => InstanceFixture.Attribute(id))));
        NativeGraphFixture.SetAttributes(files, 10, Enumerable.Range(first, 129).Select(id => (id, 1.0)).ToArray());
        var request = EffectFixture.Request(false);
        using var fixture = new EffectFixture(files, request);
        StaticAttributeQuery[] roots = dependencyFirst
            ? [new("ship", first), new("ship", first + 128)] : [new("ship", first + 128)];
        var explanation = OutputControl.Check(fixture, request, [new("ship", 9000)], roots).Explanation!;
        Assert.Equal(dependencyFirst ? -1 : 0, explanation.Evaluation.UnsupportedQueryIndex);
        if (dependencyFirst) Assert.Equal(2, explanation.Reads.Count);
        else
        {
            Assert.Equal(StaticQueryStatus.UnsupportedQueryDepth, explanation.Evaluation.Results[0].Status);
            Assert.Empty(explanation.Events); Assert.Empty(explanation.Reads); Assert.Empty(explanation.Slots);
        }
    }
}
