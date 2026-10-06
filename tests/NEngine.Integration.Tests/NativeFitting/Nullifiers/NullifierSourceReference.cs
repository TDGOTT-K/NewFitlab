using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

internal static class NullifierSourceReference
{
    // Independent frozen EveFitting.Add input construction from actual controlled raw rows, not native values.
    internal static DogmaGraph Graph(NullifierFixture f)
    {
        var definitions = Rows(f, "dogmaAttributes").ToDictionary(r => r.GetProperty("_key").GetInt32(), r =>
            new DogmaAttribute(r.GetProperty("_key").GetInt32(), r.GetProperty("name").GetString()!,
                r.TryGetProperty("unitID", out var unit) ? unit.GetInt32() : null,
                r.TryGetProperty("defaultValue", out var value) ? value.GetDouble() : null,
                r.GetProperty("stackable").GetBoolean())
            {
                MinAttributeId = r.TryGetProperty("minAttributeID", out var min) ? min.GetInt32() : null,
                MaxAttributeId = r.TryGetProperty("maxAttributeID", out var max) ? max.GetInt32() : null
            });
        var input = f.Request["items"]![0]!;
        var graph = new DogmaGraph { Definitions = definitions, Items =
            [Item(f, f.Request["shipTypeId"]!.GetValue<int>(), "ship", true, false),
             Item(f, f.Type, "module.nullifier", input["online"]!.GetValue<bool>(),
                 input["overheated"]!.GetValue<bool>())] };
        var native = f.Plan.Instances.Single(i => i.Id == "module.nullifier");
        var reference = graph.Items[1];
        Assert.Equal(reference.TypeId, native.TypeId); Assert.Equal(reference.GroupId, native.GroupId);
        Assert.Equal(reference.CategoryId, native.CategoryId);
        Assert.Equal(reference.Attributes.Keys, native.Attributes.Keys);
        Assert.Equal(reference.RequiredSkills, native.RequiredSkills);
        foreach (var (id, value) in reference.Attributes)
        {
            StaticDataFixture.Bits(value.Value, native.Attributes[id].Value);
            Assert.Equal(value.Origin, native.Attributes[id].Origin);
        }
        return graph;
    }

    private static DogmaItem Item(NullifierFixture f, int type, string id, bool online, bool hot)
    {
        var raw = Row(f, "types", type); var group = raw.GetProperty("groupID").GetInt32();
        var values = Row(f, "typeDogma", type).GetProperty("dogmaAttributes").EnumerateArray()
            .ToDictionary(a => a.GetProperty("attributeID").GetInt32(), a => a.GetProperty("value").GetDouble());
        var attributes = values.ToDictionary(a => a.Key, a => new DogmaValue(a.Value, $"typeDogma:{type}:{a.Key}"));
        foreach (var (field, attribute) in new[] { ("capacity", 38), ("volume", 161), ("mass", 4) })
            if (raw.TryGetProperty(field, out var value) && !attributes.ContainsKey(attribute))
                attributes.Add(attribute, new(value.GetDouble(), $"types:{type}:{field}"));
        return new() { Id = id, TypeId = type, GroupId = group,
            CategoryId = Row(f, "groups", group).GetProperty("categoryID").GetInt32(),
            OwnerId = "pilot", ShipId = "ship", LocationId = id == "ship" ? null : "ship",
            Online = online, Overheated = hot, RequiredSkills = EveRequiredSkills.Read(values, type),
            Attributes = attributes };
    }

    internal static JsonElement Row(NullifierFixture f, string table, int id)
        => Rows(f, table).Single(r => r.GetProperty("_key").GetInt32() == id);

    private static IEnumerable<JsonElement> Rows(NullifierFixture f, string table)
    {
        var rows = f.Files.Content.Where(p => Path.GetFileName(p.Key) == table + ".jsonl")
            .SelectMany(p => StaticDataFixture.Lines(p.Value)).Select(l => JsonDocument.Parse(l).RootElement);
        foreach (var group in rows.GroupBy(r => r.GetProperty("_key").GetInt32()))
        {
            Assert.All(group, r => Assert.Equal(group.First().GetRawText(), r.GetRawText()));
            yield return group.First();
        }
    }

    internal static void Failure(NullifierFixture f, string code, string message, string? path = null,
        bool publicCoverage = false)
    {
        f.Admit(); NullifierComparisons.Sources(f); var graph = Graph(f);
        var module = graph.Items[1]; var raw = Row(f, "dogmaEffects", 8117);
        var isDefault = Row(f, "typeDogma", f.Type).GetProperty("dogmaEffects").EnumerateArray()
            .Single(e => e.GetProperty("effectID").GetInt32() == 8117).GetProperty("isDefault").GetBoolean();
        var error = Assert.Throws<EngineException>(() => EveNullifier.Validate(graph, module, raw, isDefault));
        Assert.Equal(code, error.Code); Assert.Equal(message, error.Message);
        Assert.Null(error.Details); Assert.Null(error.Issues);
        var actual = EveOrdinaryEffectApplication.Compile(f.Plan, f.Data); f.Actual = actual;
        Assert.Null(actual.Plan); Assert.NotNull(actual.Error);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == module.Id && c.EffectId == 8117);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Null(row.TargetCount);
        var declaration = row.Error!.Declaration!;
        Assert.Equal(code, row.Error.Code); Assert.Equal(message, declaration.Detail);
        Assert.Null(declaration.ModifierIndex); Assert.NotNull(declaration.Source);
        Assert.Contains(f.Data.Records, r => ReferenceEquals(r, declaration.Source));
        Assert.Same(f.Data.Effects.Single(e => e.Record.Id == 8117).Record, row.EffectSource);
        Assert.Same(f.Data.TypeDogma.Single(d => d.Record.Id == f.Type).Record, row.TypeDogmaSource);
        if (path is not null) Assert.Equal(path, declaration.Path);
        if (actual.StateDiagnostics.Count == 0)
        {
            Assert.Equal(code, actual.Error.Code); Assert.Same(row.Error, actual.Error);
            Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
        }
        if (publicCoverage)
        {
            var reference = f.Observe(); Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            NullifierComparisons.Coverage(reference.Analysis, actual);
        }
    }
}
