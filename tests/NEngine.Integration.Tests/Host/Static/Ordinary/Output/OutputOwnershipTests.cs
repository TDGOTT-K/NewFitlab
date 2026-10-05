using System.Globalization;
using System.Text.Json.Nodes;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.Host.Static.Explanation.Output;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

public sealed class OutputOwnershipTests
{
    [Fact]
    public async Task Culture_interleaving_and_independent_bytes_leave_original_objects_unchanged()
    {
        var files = WeaponTailFixture.Files(missile: true); files.Seal(); var data = files.Admit();
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request(1)); var run = OutputPipeline.Run(data, input);
        var value = EveOrdinaryStaticOutput.Serialize(run.Value);
        var explanation = EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation);
        var events = run.Explanation.Explanation!.Events.ToArray();
        var reads = run.Value.Qualification!.Reads.ToArray();
        var saved = CultureInfo.CurrentCulture;
        try
        {
            foreach (var separator in new[] { ",", ";", ":", "x" })
            {
                var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                culture.NumberFormat.NumberDecimalSeparator = separator; culture.NumberFormat.NegativeSign = "~";
                CultureInfo.CurrentCulture = culture;
                Assert.Equal(value, EveOrdinaryStaticOutput.Serialize(run.Value));
                Assert.Equal(explanation, EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation));
            }
        }
        finally { CultureInfo.CurrentCulture = saved; }
        var other = OutputPipeline.Run(data, System.Text.Encoding.UTF8.GetBytes("{}"));
        OutputModelAssertions.Check(other); OutputModelAssertions.Check(run);
        Assert.Equal(events, run.Explanation.Explanation.Events); Assert.Equal(reads, run.Value.Qualification.Reads);
        var secondValue = EveOrdinaryStaticOutput.Serialize(run.Value);
        var secondExplanation = EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation);
        Assert.NotSame(value, secondValue); Assert.NotSame(explanation, secondExplanation);
        Array.Fill(value, (byte)0); Array.Fill(explanation, (byte)0); Array.Fill(input, (byte)0);
        Assert.Equal(secondValue, EveOrdinaryStaticOutput.Serialize(run.Value));
        Assert.Equal(secondExplanation, EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation));
        var concurrent = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation))).ToArray();
        var outputs = await Task.WhenAll(concurrent);
        Assert.All(outputs, bytes => Assert.Equal(secondExplanation, bytes));
        for (var i = 1; i < outputs.Length; i++) Assert.NotSame(outputs[0], outputs[i]);
    }

    [Fact]
    public void Explicit_v1_keeps_original_helpers_and_complete_embedded_bytes()
    {
        var files = WeaponTailFixture.Files(); files.Seal(); var service = new EveNativeStaticService(files.Admit());
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request(1));
        StaticAttributeQuery[] users = [new("ship", 49), new("module.z.gun.20", 51)];
        var value = service.Evaluate(input, [], users);
        var explanation = EveNativeStaticExplanation.ExplainInitialEvaluation(service, input, [], users);
        Assert.Null(value.Application); Assert.Null(value.ChargeValidation); Assert.Null(value.Qualification);
        Assert.Null(value.QualificationPlanning); Assert.Null(explanation.Application);
        using var checkedValue = NEngine.Integration.Tests.Host.Static.Output.OutputAssertions.Check(value);
        var legacy = ExplanationOutputAssertions.Check(explanation);
        using var document = System.Text.Json.JsonDocument.Parse(legacy);
        Assert.Equal(System.Text.Encoding.UTF8.GetString(EveNativeStaticOutput.Serialize(value)),
            document.RootElement.GetProperty("result").GetRawText());
        OutputModelAssertions.Check(new(value, explanation));
    }

    [Theory]
    [InlineData("missing-field")] [InlineData("null")] [InlineData("bits")] [InlineData("class")]
    [InlineData("read-order")] [InlineData("source")] [InlineData("field-order")]
    public void Contract_assertions_reject_field_null_bit_source_and_order_corruption(string mutation)
    {
        var files = WeaponTailFixture.Files(); files.Seal();
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request(1)));
        var original = JsonNode.Parse(EveOrdinaryStaticOutput.Serialize(run.Value))!["qualification"]!.AsObject();
        var altered = original.DeepClone().AsObject(); var reads = altered["reads"]!.AsArray();
        switch (mutation)
        {
            case "missing-field": altered.Remove("warnings"); break;
            case "null": altered["failure"] = new JsonObject(); break;
            case "bits": reads[0]!["valueBits"] = "0000000000000000"; break;
            case "class": reads[0]!["valueClass"] = "nan"; break;
            case "read-order":
                var first = reads[0]!.DeepClone(); reads[0] = reads[1]!.DeepClone(); reads[1] = first; break;
            case "source": reads[0]!["source"]!["definition"]!["record"]!["sources"]![0]!["line"] = -1; break;
            case "field-order":
                var fields = altered.Reverse().Select(p => (p.Key, Value: p.Value?.DeepClone())).ToArray();
                altered.Clear(); foreach (var (key, value) in fields) altered.Add(key, value); break;
        }
        using var json = System.Text.Json.JsonDocument.Parse(altered.ToJsonString());
        Assert.ThrowsAny<Exception>(() => OutputModelAssertions.Check(json.RootElement,
            run.Value.Qualification, run.Value.Evaluation!.Qualification));
        using var unchanged = System.Text.Json.JsonDocument.Parse(original.ToJsonString());
        OutputModelAssertions.Check(unchanged.RootElement, run.Value.Qualification,
            run.Value.Evaluation!.Qualification);
    }
}
