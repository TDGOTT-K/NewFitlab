using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillReference;

public sealed class SkillComparatorTests
{
    [Theory]
    [InlineData("missing-detail")]
    [InlineData("extra-detail")]
    [InlineData("dependencies-order")]
    [InlineData("issues-order")]
    [InlineData("diagnostics-order")]
    [InlineData("null")]
    [InlineData("one-bit")]
    [InlineData("trace-bit")]
    [InlineData("missing-warning")]
    public void Complete_comparator_rejects_fixed_field_order_null_and_bit_corruptions(string kind)
    {
        var expected = SkillJson.Read("trained-low.json");
        var changed = expected.DeepClone();
        var analysis = changed["Actual"]!["Analysis"]!;
        var errors = analysis["Errors"]!.AsArray();
        var details = errors[0]!["Details"]!.AsObject();
        switch (kind)
        {
            case "missing-detail": Assert.True(details.Remove("TypeId")); break;
            case "extra-detail": details["AttributeId"] = 280; break;
            case "dependencies-order": Swap(details["Dependencies"]!.AsArray()); break;
            case "issues-order": Swap(errors); break;
            case "diagnostics-order": Swap(changed["Sources"]!["Diagnostics"]!.AsArray()); break;
            case "null": changed["Compile"]!["Failure"]!["Issues"] = new JsonArray(); break;
            case "one-bit": details["Used"] = "3ff0000000000001"; break;
            case "trace-bit": analysis["Resources"]![0]!["Used"] = "4041c66666666667"; break;
            case "missing-warning": Assert.True(analysis.AsObject().Remove("Warnings")); break;
        }
        Assert.False(JsonNode.DeepEquals(expected, changed));
        Assert.IsAssignableFrom<Xunit.Sdk.XunitException>(Record.Exception(() => SkillJson.Equal(expected, changed)));
        SkillJson.Equal(expected, expected.DeepClone());
    }

    [Fact]
    public void Existing_capture_directory_is_rejected_without_touching_prior_evidence()
    {
        var directory = Path.Combine(StaticDataFixture.Root, ".tools/T148-overwrite", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var marker = Path.Combine(directory, "prior.txt");
        File.WriteAllText(marker, "prior failed or successful capture");
        Assert.IsAssignableFrom<Xunit.Sdk.XunitException>(Record.Exception(() => SkillCapture.Run(directory)));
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
