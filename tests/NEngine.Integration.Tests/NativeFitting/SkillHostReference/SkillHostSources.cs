using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillHostReference;

internal static class SkillHostSources
{
    internal static object Project(EveFitInstancePlan plan)
    {
        var types = plan.Instances.Select(i => i.TypeId).ToHashSet();
        var dogma = plan.Data.TypeDogma.Where(t => types.Contains(t.Record.Id)).ToArray();
        var effects = dogma.SelectMany(t => t.Effects).Select(e => e.EffectId).ToHashSet();
        var attributes = plan.Instances.SelectMany(i => i.Attributes.Keys).ToHashSet();
        return new
        {
            Skill = SkillSources.Project(plan), plan.DeclaredStates,
            Instances = plan.Instances.Select(i => new
            {
                i.Id, i.TypeId, i.GroupId, i.CategoryId, i.OwnerId, i.ShipId, i.LocationId, i.OtherId,
                i.Online, i.Overheated,
                Attributes = i.Attributes.Select(p => new { AttributeId = p.Key, p.Value.Value,
                    p.Value.Origin, Source = SkillSources.Record(p.Value.Source) }),
            }),
            TypeDogma = dogma.Select(t => new { Record = SkillSources.Record(t.Record), t.Attributes, t.Effects }),
            Definitions = plan.Definitions.Where(d => attributes.Contains(d.Record.Id)).Select(d => new
            { Record = SkillSources.Record(d.Record), d.Name, d.UnitId, d.DefaultValue, d.Stackable,
                d.MinAttributeId, d.MaxAttributeId }),
            Effects = plan.Data.Effects.Where(e => effects.Contains(e.Record.Id)).Select(e => new
            {
                Record = SkillSources.Record(e.Record), e.Name, e.CategoryId, e.Status,
                e.DischargeAttributeId, e.DurationAttributeId, e.RangeAttributeId, e.FalloffAttributeId,
                e.TrackingSpeedAttributeId, e.Modifiers,
            }),
        };
    }

    internal static void VerifyFiles(StaticDataFixture files)
    {
        Assert.Equal(31, files.Content.Count);
        foreach (var entry in files.Manifest["files"]!.AsArray())
        {
            var bytes = files.Content[entry!["path"]!.GetValue<string>()];
            Assert.Equal(entry["bytes"]!.GetValue<int>(), bytes.Length);
            Assert.Equal(entry["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            Assert.Equal(entry["gitBlob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
        }
    }

    internal static void Verify(EveFitInstancePlan plan, StaticDataFixture files)
    {
        var check = new SourceCheck(files);
        foreach (var instance in plan.Instances)
        {
            if (instance.TypeSource is { } type)
            {
                check.Record(type);
                Assert.Equal(instance.GroupId, type.Raw.GetProperty("groupID").GetInt32());
                var group = plan.Data.Groups.Single(g => g.Record.Id == instance.GroupId);
                check.Record(group.Record);
                Assert.Equal(instance.CategoryId, group.CategoryId);
                check.Record(plan.Data.Categories.Single(g => g.Record.Id == group.CategoryId).Record);
            }
            foreach (var pair in instance.Attributes)
            {
                var value = pair.Value;
                check.Record(value.Source);
                var definition = plan.Definitions.Single(d => d.Record.Id == pair.Key);
                check.Record(definition.Record);
                Assert.Equal(definition.Name, definition.Record.Raw.GetProperty("name").GetString());
                Assert.Equal(definition.UnitId, StaticDataFixture.OptionalId(definition.Record.Raw, "unitID"));
                StaticDataFixture.Bits(definition.DefaultValue,
                    StaticDataFixture.OptionalNumber(definition.Record.Raw, "defaultValue"));
                if (pair.Key == 280 && instance.CategoryId == 16) continue; // SkillSourceAssertions checks input.
                foreach (var source in value.Source.Sources)
                {
                    var raw = source.Raw;
                    double number;
                    if (value.Source.Table == EveStaticTable.Types)
                    {
                        var field = pair.Key switch { 38 => "capacity", 161 => "volume", 4 => "mass",
                            _ => throw new InvalidOperationException("Unexpected types attribute.") };
                        Assert.Equal($"types:{instance.TypeId}:{field}", value.Origin);
                        number = raw.GetProperty(field).GetDouble();
                    }
                    else
                    {
                        Assert.Equal(EveStaticTable.TypeDogma, value.Source.Table);
                        number = raw.GetProperty("dogmaAttributes").EnumerateArray().Single(a =>
                            a.GetProperty("attributeID").GetInt32() == pair.Key).GetProperty("value").GetDouble();
                        Assert.Equal(instance.Id == "pilot" ? "sde_character_type_1373/" + pair.Key
                            : $"typeDogma:{instance.TypeId}:{pair.Key}", value.Origin);
                    }
                    Assert.Equal(BitConverter.DoubleToInt64Bits(number), BitConverter.DoubleToInt64Bits(value.Value));
                }
            }
        }
        var types = plan.Instances.Select(i => i.TypeId).ToHashSet();
        foreach (var dogma in plan.Data.TypeDogma.Where(t => types.Contains(t.Record.Id)))
        {
            check.Record(dogma.Record);
            foreach (var source in dogma.Record.Sources)
            {
                var rawEffects = source.Raw.TryGetProperty("dogmaEffects", out var raw)
                    ? raw.EnumerateArray().ToArray() : [];
                Assert.Equal(dogma.Effects.Count, rawEffects.Length);
                for (var i = 0; i < rawEffects.Length; i++)
                {
                    Assert.Equal(dogma.Effects[i].EffectId, rawEffects[i].GetProperty("effectID").GetInt32());
                    Assert.Equal(dogma.Effects[i].IsDefault, rawEffects[i].GetProperty("isDefault").GetBoolean());
                }
            }
            foreach (var reference in dogma.Effects)
            {
                var effect = plan.Data.Effects.Single(e => e.Record.Id == reference.EffectId);
                check.Record(effect.Record);
                foreach (var source in effect.Record.Sources)
                {
                    Assert.Equal(effect.Name, source.Raw.GetProperty("name").GetString());
                    Assert.Equal(effect.CategoryId, source.Raw.GetProperty("effectCategoryID").GetInt32());
                    var modifiers = source.Raw.TryGetProperty("modifierInfo", out var raw)
                        ? raw.EnumerateArray().ToArray() : [];
                    Assert.Equal(effect.Modifiers.Count, modifiers.Length);
                    for (var i = 0; i < modifiers.Length; i++)
                    {
                        SkillJson.Equal(JsonNode.Parse(modifiers[i].GetRawText()),
                            JsonNode.Parse(effect.Modifiers[i].Raw.GetRawText()));
                        Assert.Equal(StaticDataFixture.OptionalId(modifiers[i], "operation"),
                            effect.Modifiers[i].Operation);
                    }
                }
            }
        }
    }

    // Only file hashing/decoding is cached. Every original reference still checks its full identity and Raw.
    private sealed class SourceCheck(StaticDataFixture files)
    {
        private readonly Dictionary<string, (int Bytes, string Sha, string Blob, string[] Lines)> cache =
            new(StringComparer.Ordinal);
        internal void Record(EveStaticRecord record)
        {
            Assert.NotEmpty(record.Sources);
            foreach (var source in record.Sources)
            {
                if (!cache.TryGetValue(source.File.Path, out var entry))
                {
                    var bytes = files.Content[source.File.Path];
                    using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
                    var lines = new List<string>();
                    while (reader.ReadLine() is { } decoded) lines.Add(decoded);
                    entry = (bytes.Length, StaticDataFixture.Hash(bytes), StaticDataFixture.Blob(bytes),
                        lines.ToArray());
                    cache.Add(source.File.Path, entry);
                }
                Assert.Equal(entry.Bytes, source.File.Bytes);
                Assert.Equal(entry.Sha, source.File.Sha256); Assert.Equal(entry.Blob, source.File.GitBlob);
                Assert.InRange(source.Line, 1, entry.Lines.Length);
                var line = entry.Lines[source.Line - 1];
                Assert.Equal(line, source.RawLine);
                var parsed = JsonNode.Parse(line)!;
                Assert.Equal(record.Id, parsed["_key"]!.GetValue<int>());
                SkillJson.Equal(parsed, JsonNode.Parse(source.Raw.GetRawText()));
                SkillJson.Equal(JsonNode.Parse(record.Raw.GetRawText()), JsonNode.Parse(source.Raw.GetRawText()));
                var table = Path.GetFileNameWithoutExtension(source.File.Path);
                Assert.Equal(record.Table.ToString(), table == "attributes" ? "DogmaAttributes"
                    : char.ToUpperInvariant(table[0]) + table[1..]);
                Assert.Equal(EveStaticMetadataStatus.ReferencesAdmitted, record.Status);
            }
        }
    }
}
