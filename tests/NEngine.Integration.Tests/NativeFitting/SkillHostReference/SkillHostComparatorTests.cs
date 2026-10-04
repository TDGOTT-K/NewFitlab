using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillHostReference;

public sealed class SkillHostComparatorTests
{
    [Theory]
    [InlineData("missing-field")]
    [InlineData("extra-field")]
    [InlineData("null")]
    [InlineData("errors-order")]
    [InlineData("dependencies-order")]
    [InlineData("diagnostic-order")]
    [InlineData("diagnostic-value")]
    [InlineData("value-bit")]
    public void Full_comparator_rejects_actual_field_null_array_diagnostic_and_bit_corruptions(string kind)
    {
        var expected = SkillHostReferenceTests.Read(kind == "diagnostic-order"
            ? "skill-bad-pair.json" : "skill-offline-rig.json");
        var changed = expected.DeepClone();
        var errors = changed["Actual"]!["Analysis"]?["Errors"]?.AsArray();
        var diagnostic = changed["Sources"]!["Skill"]!["Diagnostics"]!.AsArray();
        var skillError = errors?.Single(e => e!["Code"]!.GetValue<string>() == "SKILL_REQUIRED"
            && e["InstanceId"]!.GetValue<string>() == "module.gyro1");
        switch (kind)
        {
            case "missing-field": Assert.True(changed["Actual"]!.AsObject().Remove("AnalyzeFailure")); break;
            case "extra-field": skillError!["Details"]!["AttributeId"] = 280; break;
            case "null": changed["Compile"]!["Failure"]!["Issues"] = new JsonArray(); break;
            case "errors-order": Swap(errors!); break;
            case "dependencies-order": Swap(skillError!["Details"]!["Dependencies"]!.AsArray()); break;
            case "diagnostic-order": Swap(diagnostic); break;
            case "diagnostic-value": diagnostic[0]!["ActualLevel"] = 1; break;
            case "value-bit": skillError!["Details"]!["Used"] = "0000000000000001"; break;
        }
        Assert.False(JsonNode.DeepEquals(expected, changed));
        Assert.IsAssignableFrom<Xunit.Sdk.XunitException>(Record.Exception(() => SkillJson.Equal(expected, changed)));
        SkillJson.Equal(expected, expected.DeepClone());
    }

    [Fact]
    public void Existing_capture_directory_is_rejected_without_modifying_old_evidence()
    {
        var directory = Path.Combine(StaticDataFixture.Root, ".tools/T149-overwrite", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var marker = Path.Combine(directory, "prior.txt");
        File.WriteAllText(marker, "prior failed or successful capture");
        Assert.IsAssignableFrom<Xunit.Sdk.XunitException>(Record.Exception(() => SkillHostCapture.Run(directory)));
        Assert.Equal("prior failed or successful capture", File.ReadAllText(marker));
        Assert.Single(Directory.GetFiles(directory));
    }

    private static void Swap(JsonArray array)
    {
        Assert.True(array.Count > 1);
        var first = array[0]!.DeepClone(); var second = array[1]!.DeepClone();
        array[0] = second; array[1] = first;
    }
}
