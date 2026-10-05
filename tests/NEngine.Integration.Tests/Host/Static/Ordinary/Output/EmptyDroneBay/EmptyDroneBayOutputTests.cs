using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output.EmptyDroneBay;

public sealed class EmptyDroneBayOutputTests
{
    [Theory]
    [InlineData("natural", "40d3880000000000", 0)]
    [InlineData("range-upper", "41cdcd6500000000", 0)]
    [InlineData("final-zero", "0000000000000000", 0)]
    [InlineData("final-minus-zero", "8000000000000000", 0)]
    [InlineData("count-intmax", "40d3880000000000", 2147483647)]
    [InlineData("negative-zero", "8000000000000000", 0)]
    public void Scope6_projects_fixed_complete_bay_after_original_fields_in_both_modes(
        string name, string rangeBits, int maximum)
    {
        var run = Run(name); Assert.Equal(EveNativeStaticState.Evaluated, run.Value.State);
        Assert.Equal(EveNativeStaticState.Evaluated, run.Explanation.State); OutputModelAssertions.Check(run);
        using var json = JsonDocument.Parse(EveOrdinaryStaticOutput.Serialize(run.Value));
        var qualification = json.RootElement.GetProperty("qualification");
        Assert.Equal("droneBay", qualification.EnumerateObject().Last().Name);
        var bay = qualification.GetProperty("droneBay");
        Assert.Equal(new[] { "capacityCubicMeters", "capacityCubicMetersBits", "capacityCubicMetersClass",
            "bandwidthMegabitsPerSecond", "bandwidthMegabitsPerSecondBits", "bandwidthMegabitsPerSecondClass",
            "maximumActive", "controlRangeMeters", "controlRangeMetersBits", "controlRangeMetersClass",
            "countRead", "rangeRead", "capacityRead", "bandwidthRead", "reads" },
            bay.EnumerateObject().Select(p => p.Name));
        Assert.Equal(maximum, bay.GetProperty("maximumActive").GetInt32());
        Assert.Equal(rangeBits, bay.GetProperty("controlRangeMetersBits").GetString());
        Assert.Equal("finite", bay.GetProperty("controlRangeMetersClass").GetString());
        var zeroBits = name == "negative-zero" ? "8000000000000000" : "0000000000000000";
        Assert.Equal(zeroBits, bay.GetProperty("capacityCubicMetersBits").GetString());
        Assert.Equal(zeroBits, bay.GetProperty("bandwidthMegabitsPerSecondBits").GetString());
        var reads = qualification.GetProperty("reads"); var n = reads.GetArrayLength();
        Assert.Equal(new[] { 352, 458, 283, 1271 }, bay.GetProperty("reads").EnumerateArray()
            .Select(r => r.GetProperty("key").GetProperty("attributeId").GetInt32()));
        Assert.Equal(reads[n - 6].GetRawText(), bay.GetProperty("countRead").GetRawText());
        Assert.Equal(reads[n - 3].GetRawText(), bay.GetProperty("rangeRead").GetRawText());
        Assert.Equal(reads[n - 2].GetRawText(), bay.GetProperty("capacityRead").GetRawText());
        Assert.Equal(reads[n - 1].GetRawText(), bay.GetProperty("bandwidthRead").GetRawText());
        foreach (var entry in new[] { "countRead", "rangeRead", "capacityRead", "bandwidthRead" }
            .Select((field, index) => (field, index)))
            Assert.Equal(bay.GetProperty(entry.field).GetRawText(), bay.GetProperty("reads")[entry.index].GetRawText());
        var oldValue = EveNativeStaticOutput.Serialize(run.Value);
        Assert.Equal(Encoding.UTF8.GetString(oldValue), json.RootElement.GetProperty("result").GetRawText());
        var bytes = EveOrdinaryStaticOutput.Serialize(run.Value);
        var explained = EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation);
        var untouched = explained.ToArray(); Array.Fill(bytes, (byte)0); Array.Fill(explained, (byte)0);
        Assert.Equal(untouched, EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation));
        Assert.Equal(json.RootElement.GetRawText(),
            Encoding.UTF8.GetString(EveOrdinaryStaticOutput.Serialize(run.Value)));
    }

    [Theory]
    [InlineData("range-over")] [InlineData("final-negative")] [InlineData("count-over-final-negative")]
    [InlineData("count-negative")] [InlineData("bay-unit")]
    public void Scope6_rejection_has_explicit_null_bay_complete_prefix_and_no_user_publication(string name)
    {
        var run = Run(name); OutputModelAssertions.Check(run);
        Assert.Equal(EveNativeStaticState.QualificationRejected, run.Value.State);
        Assert.Equal(EveNativeStaticState.QualificationRejected, run.Explanation.State);
        Assert.Null(run.Value.Qualification!.DroneBay); Assert.Null(run.Explanation.Qualification!.DroneBay);
        Assert.Empty(run.Value.Evaluation!.CompletedRootIndices); Assert.Empty(run.Explanation.Explanation!.Reads);
        using var json = JsonDocument.Parse(EveOrdinaryStaticOutput.Serialize(run.Value));
        var q = json.RootElement.GetProperty("qualification");
        Assert.Equal("droneBay", q.EnumerateObject().Last().Name);
        Assert.Equal(JsonValueKind.Null, q.GetProperty("droneBay").ValueKind);
        if (name is "range-over" or "final-negative" or "count-over-final-negative")
        {
            var failure = q.GetProperty("failure");
            Assert.Equal("DroneControlRange", failure.GetProperty("kind").GetString());
            Assert.Equal("EVE_DRONE_CONTROL_RANGE", failure.GetProperty("code").GetString());
            Assert.Equal(EmptyDroneBayFixture.RangeMessage, failure.GetProperty("message").GetString());
            foreach (var field in new[] { "readIndex", "attempt", "capability", "details", "issues",
                "weaponContext", "reloadContext" })
                Assert.Equal(JsonValueKind.Null, failure.GetProperty(field).ValueKind);
            Assert.Equal(8, q.GetProperty("resources").GetArrayLength());
            Assert.Equal(2, q.GetProperty("completedWeaponTails").GetArrayLength());
            Assert.Equal(458, q.GetProperty("reads").EnumerateArray().Last().GetProperty("key")
                .GetProperty("attributeId").GetInt32());
        }
    }

    [Fact]
    public void Rejection_before_qualification_keeps_null_stage_and_does_not_invent_bay()
    {
        var run = EmptyDroneBayOutputPipeline.Run(EmptyDroneBayFixture.Files().Admit(), Encoding.UTF8.GetBytes("{}"));
        OutputModelAssertions.Check(run); Assert.Null(run.Value.Qualification);
        Assert.Null(run.Explanation.Qualification);
        using var json = JsonDocument.Parse(EveOrdinaryStaticOutput.Serialize(run.Value));
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("qualification").ValueKind);
        Assert.DoesNotContain("droneBay", json.RootElement.GetRawText());
    }

    [Fact]
    public void Both_real_output_modes_propagate_overflow_without_any_success_container()
    {
        var data = EmptyDroneBayFixture.Files("count-intmax-plus-one").Admit();
        Assert.Equal(EmptyDroneBayFixture.OverflowMessage, Assert.Throws<OverflowException>(() =>
            EmptyDroneBayOutputPipeline.Run(data, EmptyDroneBayFixture.Input())).Message);
        Assert.Equal(EmptyDroneBayFixture.OverflowMessage, Assert.Throws<OverflowException>(() =>
            EmptyDroneBayOutputPipeline.Run(data, EmptyDroneBayFixture.Input(), explainFirst: true)).Message);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void Explicit_old_scopes_keep_original_schema_without_bay_and_preserve_embedded_v1_bytes(int scope)
    {
        var run = EmptyDroneBayOutputPipeline.Run(EmptyDroneBayFixture.Files().Admit(),
            EmptyDroneBayFixture.Input(), scope);
        Assert.Equal(scope, (int)run.Value.Qualification!.Scope);
        Assert.Equal(scope, (int)run.Explanation.Qualification!.Scope); OutputModelAssertions.Check(run);
        Assert.Null(run.Value.Qualification.DroneBay); Assert.Null(run.Explanation.Qualification.DroneBay);
        using var json = JsonDocument.Parse(EveOrdinaryStaticOutput.Serialize(run.Value));
        var q = json.RootElement.GetProperty("qualification");
        Assert.False(q.TryGetProperty("droneBay", out _));
        Assert.Equal("evaluationQualification", q.EnumerateObject().Last().Name);
        Assert.Equal(Encoding.UTF8.GetString(EveNativeStaticOutput.Serialize(run.Value)),
            json.RootElement.GetProperty("result").GetRawText());
        if (scope == 4)
        {
            // The existing helper still explicitly selects Scope4; its complete bytes must match.
            var old = OutputPipeline.Run(run.Value.InstanceAdmission.Plan!.Data, EmptyDroneBayFixture.Input(),
                [new("ship", 283), new("pilot", 458, true)]);
            Assert.Equal(EveOrdinaryStaticOutput.Serialize(old.Value), EveOrdinaryStaticOutput.Serialize(run.Value));
            Assert.Equal(EveOrdinaryStaticExplanationOutput.Serialize(old.Explanation),
                EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation));
        }
        var altered = JsonNode.Parse(q.GetRawText())!.AsObject(); altered.Add("droneBay", null);
        using var extra = JsonDocument.Parse(altered.ToJsonString());
        Assert.ThrowsAny<Exception>(() => OutputModelAssertions.Check(extra.RootElement, run.Value.Qualification,
            run.Value.Evaluation!.Qualification));
    }

    [Theory]
    [InlineData("missing-bay")] [InlineData("null-bay")] [InlineData("missing-read")]
    [InlineData("null-read")] [InlineData("bits")] [InlineData("class")] [InlineData("maximum")]
    [InlineData("read-order")] [InlineData("source")] [InlineData("read-index")]
    [InlineData("plan-ordinal")] [InlineData("field-order")] [InlineData("qualification-order")]
    public void Fixed_schema_rejects_complete_field_bit_null_source_index_and_order_corruption(string mutation)
    {
        var run = Run("final-minus-zero");
        var original = JsonNode.Parse(EveOrdinaryStaticOutput.Serialize(run.Value))!["qualification"]!.AsObject();
        var altered = original.DeepClone().AsObject(); var bay = altered["droneBay"]!.AsObject();
        switch (mutation)
        {
            case "missing-bay": altered.Remove("droneBay"); break;
            case "null-bay": altered["droneBay"] = null; break;
            case "missing-read": bay.Remove("rangeRead"); break;
            case "null-read": bay["rangeRead"] = null; break;
            case "bits": bay["controlRangeMetersBits"] = "0000000000000000"; break;
            case "class": bay["controlRangeMetersClass"] = "nan"; break;
            case "maximum": bay["maximumActive"] = 1; break;
            case "read-order":
                var reads = bay["reads"]!.AsArray(); var first = reads[0]!.DeepClone();
                reads[0] = reads[1]!.DeepClone(); reads[1] = first; break;
            case "source": bay["rangeRead"]!["source"]!["definition"]!["record"]!["sources"]![0]!["line"] = -1; break;
            case "read-index": bay["capacityRead"]!["readIndex"] = -1; break;
            case "plan-ordinal": bay["capacityRead"]!["planOrdinal"] = -1; break;
            case "field-order": Reverse(bay); break;
            case "qualification-order": Reverse(altered); break;
        }
        using var bad = JsonDocument.Parse(altered.ToJsonString());
        Assert.ThrowsAny<Exception>(() => OutputModelAssertions.Check(bad.RootElement, run.Value.Qualification,
            run.Value.Evaluation!.Qualification));
        using var good = JsonDocument.Parse(original.ToJsonString());
        OutputModelAssertions.Check(good.RootElement, run.Value.Qualification, run.Value.Evaluation!.Qualification);
    }

    private static OutputRun Run(string name)
        => EmptyDroneBayOutputPipeline.Run(EmptyDroneBayFixture.Files(name).Admit(), EmptyDroneBayFixture.Input());

    private static void Reverse(JsonObject row)
    {
        var fields = row.Reverse().Select(p => (p.Key, Value: p.Value?.DeepClone())).ToArray();
        row.Clear(); foreach (var (key, value) in fields) row.Add(key, value);
    }
}
