using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullHostReference;

public sealed class HullHostComparatorTests
{
    [Theory]
    [InlineData("missing-field")]
    [InlineData("extra-field")]
    [InlineData("null")]
    [InlineData("errors-order")]
    [InlineData("dependencies-order")]
    [InlineData("hull-bit")]
    [InlineData("raw-number-bit")]
    [InlineData("source-order")]
    public void Complete_comparator_rejects_field_null_array_dependency_and_original_bit_corruptions(string kind)
    {
        var expected = HullHostReferenceTests.Read(kind == "dependencies-order" ? "hull-skill.json"
            : "hull-state.json");
        var changed = expected.DeepClone();
        var errors = changed["Actual"]!["Analysis"]!["Errors"]!.AsArray();
        switch (kind)
        {
            case "missing-field": Assert.True(changed["Actual"]!.AsObject().Remove("AnalyzeFailure")); break;
            case "extra-field": errors[0]!["Details"]!["extra"] = 1; break;
            case "null": changed["Actual"]!["AnalyzeFailure"] = new JsonObject(); break;
            case "errors-order": Swap(errors); break;
            case "dependencies-order":
                Swap(errors.Single(e => e!["Code"]!.GetValue<string>() == "SKILL_REQUIRED")!
                    ["Details"]!["Dependencies"]!.AsArray()); break;
            case "hull-bit":
                changed["Sources"]!["Hull"]!["Attributes"]!.AsArray()
                    .Single(a => a!["AttributeId"]!.GetValue<int>() == 1298)!["Value"] = "403a000000000001";
                break;
            case "raw-number-bit":
                changed["Control"]!["Changes"]![0]!["AlteredRecord"]!["dogmaAttributes"]!.AsArray()
                    .Last()!["value"] = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(26) + 1);
                break;
            case "source-order": Swap(changed["Sources"]!["Ordinary"]!["DeclaredStates"]!.AsArray()); break;
        }
        Assert.False(JsonNode.DeepEquals(expected, changed));
        Assert.IsAssignableFrom<Xunit.Sdk.XunitException>(
            Record.Exception(() => HullJson.Equal(expected, changed, "$")));
        HullJson.Equal(expected, expected.DeepClone(), "$");
    }

    [Fact]
    public void Existing_capture_directory_is_rejected_without_modifying_prior_evidence()
    {
        var directory = Path.Combine(StaticDataFixture.Root, ".tools/T152-overwrite", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var marker = Path.Combine(directory, "prior.txt");
        File.WriteAllText(marker, "prior failed or successful capture");
        Assert.IsAssignableFrom<Xunit.Sdk.XunitException>(Record.Exception(() => HullHostCapture.Run(directory)));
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
