using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.EveStaticData;

public sealed class EveStaticDataAdmissionTests
{
    [Fact]
    public void FixedFilesAndEveryOriginalRecordAndNumericBitArePreserved()
    {
        var fixture = new StaticDataFixture();
        var data = fixture.Admit();
        var listingBytes = File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/native-graphs.json"));
        Assert.Equal(StaticDataFixture.SourceHash, StaticDataFixture.Hash(listingBytes));
        var listing = JsonNode.Parse(listingBytes)!;
        Assert.Equal(31, data.Files.Count);
        Assert.Equal(6213998, data.Files.Sum(f => f.Bytes));
        Assert.Equal(26, data.Files.Count(f => f.Path.EndsWith(".jsonl", StringComparison.Ordinal)));
        Assert.Equal(6202127, data.Files.Where(f => f.Path.EndsWith(".jsonl", StringComparison.Ordinal))
            .Sum(f => f.Bytes));
        Assert.Equal("7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646", data.Binding.ManifestSha256);
        Assert.Equal("7824246951439458dc655c4b53473059c8493c3c90fa0c02d40dcfe77c86c68a", data.SubsetSha256);
        Assert.Equal(StaticDataFixture.SourceHash, data.SourceManifestSha256);
        Assert.Equal(StaticDataFixture.Commit, data.Binding.SourceCommit);
        Assert.Equal(3503375, data.Binding.BuildNumber);
        Assert.Equal(StaticDataFixture.Archive, data.Binding.OfficialArchiveSha256);
        var expected = new SortedDictionary<(EveStaticTable, int), List<(string Path, int Line, string Raw)>>();
        for (var i = 0; i < data.Files.Count; i++)
        {
            var file = data.Files[i]; var original = listing["sources"]![i]!;
            Assert.Equal(original["path"]!.GetValue<string>(), file.Path);
            Assert.Equal(original["bytes"]!.GetValue<int>(), file.Bytes);
            Assert.Equal(original["sha256"]!.GetValue<string>(), file.Sha256);
            Assert.Equal(original["gitBlob"]!.GetValue<string>(), file.GitBlob);
            var bytes = fixture.Content[file.Path];
            Assert.Equal(file.Bytes, bytes.Length);
            Assert.Equal(file.Sha256, StaticDataFixture.Hash(bytes));
            Assert.Equal(file.GitBlob, StaticDataFixture.Blob(bytes));
            if (!file.Path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var tableName = Path.GetFileNameWithoutExtension(file.Path);
            var table = tableName == "attributes" ? EveStaticTable.DogmaAttributes
                : Enum.Parse<EveStaticTable>(tableName, true);
            using var reader = new StringReader(System.Text.Encoding.UTF8.GetString(bytes));
            var number = 0;
            while (reader.ReadLine() is { } line)
            {
                number++;
                if (string.IsNullOrWhiteSpace(line)) continue;
                using var doc = JsonDocument.Parse(line);
                var id = doc.RootElement.GetProperty("_key").GetInt32();
                if (!expected.TryGetValue((table, id), out var sources)) expected.Add((table, id), sources = []);
                sources.Add((file.Path, number, line));
            }
        }
        Assert.Equal(4656, data.Records.Count);
        Assert.Equal(73, data.DuplicateRecords);
        Assert.Equal(expected.Keys, data.Records.Select(r => (r.Table, r.Id)));
        var differingText = 0;
        foreach (var record in data.Records)
        {
            var sources = expected[(record.Table, record.Id)];
            Assert.Equal(sources.Count, record.Sources.Count);
            Assert.True(data.TryGetRecord(record.Table, record.Id, out var lookedUp));
            Assert.Same(record, lookedUp);
            Assert.Equal(record.Sources[0].Raw.GetRawText(), record.Raw.GetRawText());
            for (var i = 0; i < sources.Count; i++)
            {
                var actual = record.Sources[i]; var original = sources[i];
                Assert.Equal(original.Path, actual.File.Path); Assert.Equal(original.Line, actual.Line);
                Assert.Equal(original.Raw, actual.RawLine);
                using var document = JsonDocument.Parse(original.Raw);
                ExactJson(document.RootElement, actual.Raw);
                Assert.True(JsonNode.DeepEquals(JsonNode.Parse(sources[0].Raw), JsonNode.Parse(original.Raw)));
                if (original.Raw != sources[0].Raw) differingText++;
            }
        }
        Assert.Equal(3, differingText);
        Assert.Equal(new[] { 1117, 1045, 1126, 1048, 37, 160, 11, 30, 13, 18, 11, 40 },
            Enum.GetValues<EveStaticTable>().Select(t => data.Enumerate(t).Count()));
        VerifyCoreFields(data);
    }

    private static void VerifyCoreFields(AdmittedEveStaticData data)
    {
        Assert.Equal(1117, data.Types.Count); Assert.Equal(1045, data.TypeDogma.Count);
        Assert.Equal(1126, data.Attributes.Count); Assert.Equal(1048, data.Effects.Count);
        Assert.Equal(37, data.Units.Count); Assert.Equal(160, data.Groups.Count);
        Assert.Equal(11, data.Categories.Count);
        foreach (var type in data.Types)
        {
            var raw = type.Record.Raw;
            ExactJson(raw.GetProperty("name"), type.Name);
            Assert.Equal(raw.GetProperty("groupID").GetInt32(), type.GroupId);
            Assert.Equal(raw.GetProperty("published").GetBoolean(), type.Published);
            StaticDataFixture.Bits(StaticDataFixture.OptionalNumber(raw, "mass"), type.Mass);
            StaticDataFixture.Bits(StaticDataFixture.OptionalNumber(raw, "volume"), type.Volume);
            StaticDataFixture.Bits(StaticDataFixture.OptionalNumber(raw, "capacity"), type.Capacity);
        }
        foreach (var group in data.Groups)
        {
            ExactJson(group.Record.Raw.GetProperty("name"), group.Name);
            Assert.Equal(group.Record.Raw.GetProperty("categoryID").GetInt32(), group.CategoryId);
            Assert.Equal(group.Record.Raw.GetProperty("published").GetBoolean(), group.Published);
        }
        foreach (var category in data.Categories)
        {
            ExactJson(category.Record.Raw.GetProperty("name"), category.Name);
            Assert.Equal(category.Record.Raw.GetProperty("published").GetBoolean(), category.Published);
        }
        foreach (var unit in data.Units) Assert.Equal(unit.Record.Raw.GetProperty("name").GetString(), unit.Name);
        foreach (var attribute in data.Attributes)
        {
            var raw = attribute.Record.Raw;
            Assert.Equal(raw.GetProperty("name").GetString(), attribute.Name);
            Assert.Equal(raw.GetProperty("stackable").GetBoolean(), attribute.Stackable);
            Assert.Equal(StaticDataFixture.OptionalId(raw, "unitID"), attribute.UnitId);
            StaticDataFixture.Bits(StaticDataFixture.OptionalNumber(raw, "defaultValue"), attribute.DefaultValue);
            Assert.Equal(StaticDataFixture.OptionalId(raw, "minAttributeID"), attribute.MinAttributeId);
            Assert.Equal(StaticDataFixture.OptionalId(raw, "maxAttributeID"), attribute.MaxAttributeId);
        }
        foreach (var dogma in data.TypeDogma)
        {
            var raw = dogma.Record.Raw;
            var attributes = raw.TryGetProperty("dogmaAttributes", out var a) ? a.EnumerateArray().ToArray() : [];
            var effects = raw.TryGetProperty("dogmaEffects", out var e) ? e.EnumerateArray().ToArray() : [];
            Assert.Equal(attributes.Length, dogma.Attributes.Count); Assert.Equal(effects.Length, dogma.Effects.Count);
            for (var i = 0; i < attributes.Length; i++)
            {
                Assert.Equal(attributes[i].GetProperty("attributeID").GetInt32(), dogma.Attributes[i].AttributeId);
                StaticDataFixture.Bits(attributes[i].GetProperty("value").GetDouble(), dogma.Attributes[i].Value);
                var query = data.Attribute(dogma.Record.Id, dogma.Attributes[i].AttributeId);
                Assert.Equal(EveAttributeValueStatus.Available, query.Status);
                Assert.Equal(EveAttributeValueOrigin.Explicit, query.Origin);
                StaticDataFixture.Bits(dogma.Attributes[i].Value, query.Value);
                Assert.Same(dogma.Record, query.Source);
                Assert.Equal(data.Attributes.Single(d => d.Record.Id == dogma.Attributes[i].AttributeId).UnitId,
                    query.UnitId);
            }
            for (var i = 0; i < effects.Length; i++)
            {
                Assert.Equal(effects[i].GetProperty("effectID").GetInt32(), dogma.Effects[i].EffectId);
                Assert.Equal(effects[i].GetProperty("isDefault").GetBoolean(), dogma.Effects[i].IsDefault);
            }
        }
        foreach (var effect in data.Effects)
        {
            var raw = effect.Record.Raw;
            Assert.Equal(raw.GetProperty("name").GetString(), effect.Name);
            Assert.Equal(raw.GetProperty("effectCategoryID").GetInt32(), effect.CategoryId);
            Assert.Equal(EveEffectStatus.Unverified, effect.Status);
            Assert.Equal(StaticDataFixture.OptionalId(raw, "dischargeAttributeID"), effect.DischargeAttributeId);
            Assert.Equal(StaticDataFixture.OptionalId(raw, "durationAttributeID"), effect.DurationAttributeId);
            Assert.Equal(StaticDataFixture.OptionalId(raw, "rangeAttributeID"), effect.RangeAttributeId);
            Assert.Equal(StaticDataFixture.OptionalId(raw, "falloffAttributeID"), effect.FalloffAttributeId);
            Assert.Equal(StaticDataFixture.OptionalId(raw, "trackingSpeedAttributeID"),
                effect.TrackingSpeedAttributeId);
            var modifiers = raw.TryGetProperty("modifierInfo", out var m) ? m.EnumerateArray().ToArray() : [];
            Assert.Equal(modifiers.Length, effect.Modifiers.Count);
            for (var i = 0; i < modifiers.Length; i++)
            {
                var original = modifiers[i]; var actual = effect.Modifiers[i];
                ExactJson(original, actual.Raw);
                Assert.Equal(original.GetProperty("func").GetString(), actual.Function);
                Assert.Equal(original.GetProperty("domain").GetString(), actual.Domain);
                Assert.Equal(StaticDataFixture.OptionalId(original, "operation"), actual.Operation);
                Assert.Equal(StaticDataFixture.OptionalId(original, "modifiedAttributeID"), actual.ModifiedAttributeId);
                Assert.Equal(StaticDataFixture.OptionalId(original, "modifyingAttributeID"),
                    actual.ModifyingAttributeId);
                Assert.Equal(StaticDataFixture.OptionalId(original, "skillTypeID"), actual.SkillTypeId);
                Assert.Equal(StaticDataFixture.OptionalId(original, "groupID"), actual.GroupId);
                Assert.Equal(StaticDataFixture.OptionalId(original, "effectID"), actual.EffectId);
            }
        }
        foreach (var record in data.Records)
            Assert.Equal(record.Table <= EveStaticTable.Categories ? EveStaticMetadataStatus.ReferencesAdmitted
                : EveStaticMetadataStatus.RawOnly, record.Status);
    }

    private static void ExactJson(JsonElement expected, JsonElement actual)
    {
        Assert.Equal(expected.ValueKind, actual.ValueKind);
        Assert.Equal(expected.GetRawText(), actual.GetRawText());
        if (expected.ValueKind == JsonValueKind.Number)
            StaticDataFixture.Bits(expected.GetDouble(), actual.GetDouble());
        else if (expected.ValueKind == JsonValueKind.Object)
            foreach (var property in expected.EnumerateObject())
                ExactJson(property.Value, actual.GetProperty(property.Name));
        else if (expected.ValueKind == JsonValueKind.Array)
            for (var i = 0; i < expected.GetArrayLength(); i++) ExactJson(expected[i], actual[i]);
    }

    [Fact]
    public void ProductionAssemblyHasNoOldEngineDependency()
    {
        Assert.DoesNotContain(typeof(EveStaticDataAdmission).Assembly.GetReferencedAssemblies(),
            a => a.Name == "NEngine.Core");
        Assert.Empty(typeof(AdmittedEveStaticData).GetConstructors());
    }
}
