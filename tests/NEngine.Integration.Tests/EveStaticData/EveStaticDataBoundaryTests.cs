using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.EveStaticData;

public sealed class EveStaticDataBoundaryTests
{
    private const string Duplicate =
        "{\"maxAttributeID\":1,\"defaultValue\":-0.0,\"stackable\":true,\"unitID\":0,"
        + "\"name\":\"zero-default\",\"minAttributeID\":0,\"_key\":1}";
    private const string Bounds = "tests/fixtures/dogma-bounds-3503375/attributes.jsonl";

    [Fact]
    public void SemanticDuplicatesRetainOriginalBitsAndManifestFirstProjection()
    {
        var f = new StaticDataFixture(true); f.Content[Bounds] = Encoding.UTF8.GetBytes("\n\r\n" + Duplicate + "\n");
        f.Seal(); var files = f.Files; files.Reverse();
        var result = EveStaticDataAdmission.Compile(f.ManifestBytes, files, f.Binding);
        Assert.Null(result.Error); var data = Assert.IsType<AdmittedEveStaticData>(result.Data);
        Assert.Equal(1, data.DuplicateRecords);
        Assert.True(data.TryGetRecord(EveStaticTable.DogmaAttributes, 1, out var merged));
        Assert.Equal(2, merged!.Sources.Count);
        Assert.Equal(StaticDataFixture.MainPath("dogmaAttributes"), merged.Sources[0].File.Path);
        Assert.Equal(Bounds, merged.Sources[1].File.Path); Assert.Equal(3, merged.Sources[1].Line);
        StaticDataFixture.Bits(0.0, merged.Raw.GetProperty("defaultValue").GetDouble());
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(
            merged.Sources[1].Raw.GetProperty("defaultValue").GetDouble()));
        Assert.Equal(Duplicate, merged.Sources[1].RawLine);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(merged.Sources[0].RawLine), JsonNode.Parse(Duplicate)));
        // Moving a manifest entry changes the first source while leaving the path-sorted subset identity unchanged.
        var oldSubset = data.SubsetSha256; var entries = f.Manifest["files"]!.AsArray();
        var position = entries.Select((e, i) => (Entry: e!, Index: i))
            .Single(e => e.Entry["path"]!.GetValue<string>() == Bounds).Index;
        var first = entries[position]!.DeepClone(); entries.RemoveAt(position); entries.Insert(0, first);
        f.RehashManifest(); data = f.Admit();
        Assert.Equal(oldSubset, data.SubsetSha256);
        StaticDataFixture.Bits(-0.0, data.Attributes.Single(a => a.Record.Id == 1).DefaultValue);
    }

    [Fact]
    public void ConflictsReportBothSourcesAndArrayOrderIsSemantic()
    {
        var f = new StaticDataFixture(true);
        f.Content[Bounds] = Encoding.UTF8.GetBytes(Duplicate.Replace("-0.0", "1.0"));
        f.Seal(); var error = EveStaticDataRejectionTests.Reject(f.Compile(), EveStaticDataFailure.RecordConflict);
        Assert.Equal(Bounds, error.Path); Assert.Equal(1, error.Line); Assert.Equal(1, error.Id);
        Assert.Equal(StaticDataFixture.MainPath("dogmaAttributes"), error.OtherSource!.File.Path);
        Assert.Equal(2, error.OtherSource.Line);
        f = new(true);
        f.Set("metaGroups", "{\"_key\":0,\"unreviewed\":[1,2]}\n{\"_key\":0,\"unreviewed\":[2,1]}\n");
        f.Seal(); error = EveStaticDataRejectionTests.Reject(f.Compile(), EveStaticDataFailure.RecordConflict);
        Assert.Equal(2, error.Line); Assert.Equal(1, error.OtherSource!.Line);
    }

    [Fact]
    public void SemanticEqualityCannotHideInvalidSchemaInALaterSource()
    {
        var f = new StaticDataFixture(true);
        var raw = Duplicate.Replace("\"unitID\":0", "\"unitID\":0.0", StringComparison.Ordinal);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(f.Row("dogmaAttributes", 1).ToJsonString()),
            JsonNode.Parse(raw)));
        f.Content[Bounds] = Encoding.UTF8.GetBytes(raw); f.Seal();
        var error = EveStaticDataRejectionTests.Reject(f.Compile(), EveStaticDataFailure.Schema);
        Assert.Equal(Bounds, error.Path); Assert.Equal(1, error.Line); Assert.Equal(1, error.Id);
        Assert.Equal("unitID", error.Field);
    }

    [Fact]
    public void DefaultsZeroUnitsMissingDogmaAndUnverifiedModifiersRemainDistinct()
    {
        var f = new StaticDataFixture(true); var data = f.Admit();
        var explicitValue = data.Attribute(0, 0, true);
        Assert.Equal(EveAttributeValueOrigin.Explicit, explicitValue.Origin);
        Assert.Equal(0, explicitValue.UnitId); StaticDataFixture.Bits(-0.0, explicitValue.Value);
        Assert.Equal(EveAttributeValueStatus.ValueMissing, data.Attribute(0, 1).Status);
        var fallback = data.Attribute(0, 1, true);
        Assert.Equal(EveAttributeValueOrigin.DeclaredDefault, fallback.Origin);
        StaticDataFixture.Bits(0.0, fallback.Value); Assert.Equal(0, fallback.UnitId);
        fallback = data.Attribute(0, 2, true); StaticDataFixture.Bits(-0.0, fallback.Value);
        Assert.Null(fallback.UnitId);
        Assert.Equal(EveAttributeValueStatus.ValueMissing, data.Attribute(0, 3, true).Status);
        Assert.Null(data.Attribute(0, 3, true).Value);
        Assert.Equal(EveAttributeValueStatus.TypeMissing, data.Attribute(999, 0).Status);
        Assert.Equal(EveAttributeValueStatus.AttributeMissing, data.Attribute(0, 999).Status);
        var effect = Assert.Single(data.Effects);
        Assert.Equal(EveEffectStatus.Unverified, effect.Status);
        Assert.Equal("EffectStopper", effect.Modifiers[0].Function); Assert.Null(effect.Modifiers[0].Operation);
        Assert.Null(effect.Modifiers[0].ModifiedAttributeId); Assert.Null(effect.Modifiers[0].ModifyingAttributeId);
        Assert.Equal("target", effect.Modifiers[0].Domain);
        Assert.Equal("unknown", effect.Modifiers[0].Raw.GetProperty("target").GetString());
        Assert.Equal(456, effect.Modifiers[0].Raw.GetProperty("targetID").GetInt32());
        Assert.Equal(9, effect.Modifiers[1].Operation); Assert.Equal(-1, effect.Modifiers[2].Operation);
        f.Set("typeDogma", ""); f.Seal(); data = f.Admit();
        Assert.Single(data.Types); Assert.Empty(data.TypeDogma);
        Assert.Equal(EveAttributeValueStatus.ValueMissing, data.Attribute(0, 0, true).Status);
        StaticDataFixture.Bits(0.0, data.Attribute(0, 1, true).Value);
        f.Set("typeDogma", "{\"_key\":0}"); var row = f.Row("dogmaEffects"); row.Remove("modifierInfo");
        f.Row("dogmaEffects", row); f.Seal(); data = f.Admit();
        Assert.Empty(Assert.Single(data.TypeDogma).Attributes); Assert.Empty(Assert.Single(data.TypeDogma).Effects);
        Assert.Empty(Assert.Single(data.Effects).Modifiers);
    }

    [Fact]
    public void CallerBytesAndReturnedContainersCannotContaminateAdmission()
    {
        var f = new StaticDataFixture(true); var files = f.Files;
        var result = EveStaticDataAdmission.Compile(f.ManifestBytes, files, f.Binding);
        var data = Assert.IsType<AdmittedEveStaticData>(result.Data); Assert.Null(result.Error);
        Array.Fill(f.ManifestBytes, (byte)0);
        foreach (var bytes in f.Content.Values) Array.Fill(bytes, (byte)0);
        files.Clear();
        Assert.Equal("Control", data.Types[0].Name.GetProperty("en").GetString());
        StaticDataFixture.Bits(-0.0, data.Attribute(0, 0).Value);
        var mutableCopy = JsonNode.Parse(data.Types[0].Record.Raw.GetRawText())!; mutableCopy["groupID"] = 999;
        Assert.Equal(0, data.Types[0].GroupId);
        ReadOnly(data.Files); ReadOnly(data.Records); ReadOnly(data.Records[0].Sources); ReadOnly(data.Types);
        ReadOnly(data.Groups); ReadOnly(data.Categories); ReadOnly(data.Units); ReadOnly(data.Attributes);
        ReadOnly(data.TypeDogma); ReadOnly(data.TypeDogma[0].Attributes); ReadOnly(data.TypeDogma[0].Effects);
        ReadOnly(data.Effects); ReadOnly(data.Effects[0].Modifiers);
    }
    private static void ReadOnly<T>(IReadOnlyList<T> values)
        => Assert.Throws<NotSupportedException>(() => ((IList<T>)values).Clear());
}
