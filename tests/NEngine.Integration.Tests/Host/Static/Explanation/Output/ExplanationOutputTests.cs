using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Explanation.Output;

public sealed class ExplanationOutputTests(ExplanationRealFixture fixture) : IClassFixture<ExplanationRealFixture>
{
    [Theory]
    [InlineData("rifter-example-skills", false)] [InlineData("rifter-example-skills", true)]
    [InlineData("caracal-heavy-example-skills", false)] [InlineData("caracal-heavy-example-skills", true)]
    public void RealShipsAndReordersKeepCompleteFieldsAndFrozenApplyBits(string name, bool reordered)
    {
        var request = JsonNode.Parse(fixture.Instances.Request(name))!.AsObject();
        var rifter = name.StartsWith("rifter", StringComparison.Ordinal);
        if (reordered)
        {
            var items = request["items"]!.AsArray();
            var reversed = items.Select(i => i!.DeepClone()).Reverse().ToArray();
            items.Clear(); foreach (var item in reversed) items.Add(item);
        }
        EveNativeEffectSelection[] selections = rifter
            ? [new("module.gyro1", 89), new("module.gyro1", 92)] : [new("ship", 1024), new("ship", 5131)];
        StaticAttributeQuery[] roots = rifter
            ? [new("module.gun1", 64), new("module.gun2", 51), new("ship", 37), new("pilot", 192)]
            : [new("module.launcher1", 51), new("ship", 37), new("module.launcher2", 51), new("pilot", 192)];
        if (reordered) { Array.Reverse(selections); Array.Reverse(roots); }
        var service = new EveNativeStaticService(fixture.Instances.Data);
        var bytes = InstanceFixture.Bytes(request);
        var ordinary = ServiceAssertions.Check(service, bytes, selections, roots, fixture.Store);
        var result = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, selections, roots);
        var explanation = Assert.IsType<EveNativeQueryExplanation>(result.Explanation);
        ServiceAssertions.Evaluation(ordinary.Evaluation!, explanation.Evaluation);
        var frozen = NativeGraphOracle.Assemble(explanation.Query.InstancePlan, fixture.Store, selections);
        var checkedExplanation = ExplanationAssertions.Check(explanation.Query, frozen.Graph, frozen.Bindings);
        Assert.Equal(checkedExplanation.Events.Select(e => e.ReplayEvent),
            explanation.Events.Select(e => e.ReplayEvent));
        Assert.Equal(checkedExplanation.Slots.Select(s => s.ReplaySlot),
            explanation.Slots.Select(s => s.ReplaySlot));
        Assert.Contains(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.Apply);
        ExplanationOutputAssertions.Check(result);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void RejectedResultsSerializeWithOriginalPriorityErrorsAndPending(bool invalidInput)
    {
        var service = new EveNativeStaticService(fixture.Instances.Data);
        var bytes = invalidInput ? "{"u8.ToArray() : fixture.Instances.Request("rifter-example-skills");
        EveNativeEffectSelection[] selections = [new("module.missing", 99999)];
        StaticAttributeQuery[] roots = [new("ship", 37)];
        var ordinary = ServiceAssertions.Check(service, bytes, selections, roots);
        var result = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, selections, roots);
        Assert.Equal(ordinary.State, result.State);
        Assert.Equal(ordinary.InstanceAdmission.Error, result.InstanceAdmission.Error);
        Assert.Equal(ordinary.GraphAdmission?.Error, result.GraphAdmission?.Error);
        Assert.Null(result.Explanation);
        ExplanationOutputAssertions.Check(result);
    }

    [Fact]
    public async Task OwnershipReadOnlyInterleavingConcurrencyAndCultureHaveActualAssertions()
    {
        using var control = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request(false));
        var service = new EveNativeStaticService(control.Data);
        var request = EffectFixture.Request(false);
        request["name"] = "中文 <输出> \"name\"";
        var bytes = InstanceFixture.Bytes(request);
        EveNativeEffectSelection[] selections = [new("module.gun2", 9000)];
        StaticAttributeQuery[] roots = [new("ship", 37), new("ship", 114)];
        var ordinary = ServiceAssertions.Check(service, bytes, selections, roots, control.Store);
        var result = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, selections, roots);
        var expected = ExplanationOutputAssertions.Check(result);
        var altered = EveNativeStaticExplanationOutput.Serialize(result);
        Assert.NotSame(expected, altered); altered[0] = 0;
        Assert.Equal(expected, EveNativeStaticExplanationOutput.Serialize(result));
        Assert.Equal(expected, ExplanationOutputAssertions.Check(result));
        var text = Encoding.UTF8.GetString(expected);
        Assert.Contains("\\u4E2D", text, StringComparison.Ordinal);
        Assert.Contains("\\u003C", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
        var explanation = result.Explanation!;
        ExplanationAssertions.ReadOnly(explanation.Events); ExplanationAssertions.ReadOnly(explanation.Slots);
        ExplanationAssertions.ReadOnly(explanation.Reads);
        foreach (var separator in new[] { ",", ":", "/", "|" })
        {
            var prior = CultureInfo.CurrentCulture;
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NumberDecimalSeparator = separator;
            culture.NumberFormat.NegativeSign = "~";
            try
            {
                CultureInfo.CurrentCulture = culture;
                Assert.Equal(separator, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);
                Assert.Equal("~", CultureInfo.CurrentCulture.NumberFormat.NegativeSign);
                Assert.Equal(expected, ExplanationOutputAssertions.Check(result));
            }
            finally { CultureInfo.CurrentCulture = prior; }
        }
        var unrelated = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, [], [new("pilot", 192)]);
        var unrelatedBytes = ExplanationOutputAssertions.Check(unrelated);
        var outputs = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
            ExplanationOutputAssertions.Check(i % 2 == 0 ? result : unrelated))));
        for (var i = 0; i < outputs.Length; i++)
        {
            Assert.Equal(i % 2 == 0 ? expected : unrelatedBytes, outputs[i]);
            for (var j = 0; j < i; j++) Assert.NotSame(outputs[j], outputs[i]);
        }
        Assert.Equal(expected, ExplanationOutputAssertions.Check(result));
        ServiceAssertions.Evaluation(ordinary.Evaluation!, explanation.Evaluation);
        ServiceAssertions.Evaluation(ordinary.Evaluation!, service.Evaluate(bytes, selections, roots).Evaluation!);
    }
}
