using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.BurstJammers;

public sealed class BurstJammerBoundaryTests
{
    internal const string Metadata =
        "Reviewed burst jammer group, skill and source activation signature required.";
    internal static readonly int[] Required = [6, 73, 142, 238, 239, 240, 241];
    private static readonly string[] Fields = ["name", "effectCategoryID", "durationAttributeID",
        "dischargeAttributeID", "rangeAttributeID", "resistanceAttributeID", "isOffensive", "rangeChance",
        "electronicChance", "propulsionChance", "isAssistance", "isWarpSafe", "disallowAutoRepeat",
        "falloffAttributeID", "distribution", "fittingUsageChanceAttributeID"];

    public static IEnumerable<object[]> Signature()
    {
        foreach (var field in Fields) yield return [field];
    }

    public static IEnumerable<object[]> Attributes()
    {
        foreach (var id in Required) foreach (var kind in new[] { "missing", "negative", "unit", "both" })
            yield return [id, kind];
    }

    [Theory, MemberData(nameof(Signature))]
    public void Complete_signature_precedes_bad_source_value(string field)
        => new BurstJammerFixture().Check(f =>
        {
            f.Edit("dogmaEffects", 6714, r =>
            {
                if (field == "name") r[field] = "wrong";
                else if (field == "isOffensive") r[field] = false;
                else if (Fields.ToList().IndexOf(field) is >= 7 and <= 12) r[field] = true;
                else if (field == "durationAttributeID") r[field] = 6;
                else if (field == "effectCategoryID") r[field] = 2;
                else r[field] = 73;
            });
            Value(f, 6, -1); Failure(f, "STATIC_BURST_JAMMER_METADATA", Metadata);
        });

    [Fact]
    public void Empty_modifier_array_is_present_and_rejected_by_the_wrapper()
        => new BurstJammerFixture().Check(f =>
        {
            f.Edit("dogmaEffects", 6714, r => { r["modifierInfo"] = new JsonArray(); r["name"] = "wrong"; });
            Failure(f, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Group_and_direct_skill_are_required_before_later_malformed_flag(bool group)
        => new BurstJammerFixture().Check(f =>
        {
            if (group) f.Edit("types", f.Type, r => r["groupID"] = 38);
            else f.Edit("typeDogma", f.Type, r =>
            {
                var values = r["dogmaAttributes"]!.AsArray();
                foreach (var v in values.Where(v => new[] { 182, 183, 184, 1285, 1289, 1290 }
                    .Contains(v!["attributeID"]!.GetValue<int>())).ToArray()) values.Remove(v);
            });
            f.Edit("dogmaEffects", 6714, r => r.Remove("isOffensive"));
            Failure(f, "STATIC_BURST_JAMMER_METADATA", Metadata);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_offensive_flag_translation_respects_earlier_name_mismatch(bool badName)
        => new BurstJammerFixture().Check(f =>
        {
            f.Edit("dogmaEffects", 6714, r =>
            {
                r.Remove("isOffensive"); if (badName) r["name"] = "wrong";
            });
            Failure(f, badName ? "STATIC_BURST_JAMMER_METADATA" : "STATIC_UTILITY_METADATA",
                badName ? Metadata : "Incomplete or malformed utility effect metadata.");
        });

    [Theory, MemberData(nameof(Attributes))]
    public void Explicit_values_and_units_preserve_value_first_source_identity(int attribute, string kind)
        => new BurstJammerFixture().Check(f =>
        {
            if (kind == "missing") f.Edit("typeDogma", f.Type,
                r => r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, attribute)));
            if (kind is "negative" or "both") Value(f, attribute, -1);
            if (kind is "unit" or "both") f.Edit("dogmaAttributes", attribute,
                r => r["unitID"] = attribute == 142 ? 2 : 1);
            Failure(f, "STATIC_BURST_JAMMER_ATTRIBUTE",
                "Explicit dimensioned source parameter required: module.burst/" + attribute, attribute);
            var module = f.Plan.Instances.Single(i => i.Id == "module.burst");
            var source = kind == "unit" ? f.Plan.Definitions.Single(d => d.Record.Id == attribute).Record
                : module.Attributes.TryGetValue(attribute, out var value) ? value.Source : module.TypeSource;
            Assert.Same(source, f.Actual!.Error!.Declaration!.Source);
        });

    [Theory]
    [InlineData(6, 73)] [InlineData(73, 142)] [InlineData(142, 238)]
    [InlineData(238, 239)] [InlineData(239, 240)] [InlineData(240, 241)]
    public void All_seven_attributes_keep_original_order(int first, int later)
        => new BurstJammerFixture().Check(f =>
        {
            Value(f, first, -1); Value(f, later, -1);
            Failure(f, "STATIC_BURST_JAMMER_ATTRIBUTE",
                "Explicit dimensioned source parameter required: module.burst/" + first, first);
        });

    [Fact]
    public void Zero_cycle_is_rejected_before_strength()
        => new BurstJammerFixture().Check(f =>
        {
            Value(f, 73, 0); Value(f, 238, -1);
            Failure(f, "STATIC_BURST_JAMMER_ATTRIBUTE",
                "Explicit dimensioned source parameter required: module.burst/73", 73);
        });

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void Inactive_gate_skips_bad_signature_and_values(bool online)
        => new BurstJammerFixture(active: false, online: online).Check(f =>
        {
            f.Edit("dogmaEffects", 6714, r => r["name"] = "wrong"); Value(f, 6, -1);
            var compared = BurstJammerComparisons.Compare(f);
            BurstJammerComparisons.NoTargetEdges(f, compared.Plan, false);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Nondefault_obeys_original_declared_state_gate(bool active)
        => new BurstJammerFixture(active: active).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 6714)!["isDefault"] = false);
            f.Edit("dogmaEffects", 6714, r => r["name"] = "wrong");
            f.Admit(); var reference = f.Observe(); var actual = BurstJammerComparisons.Native(f);
            BurstJammerComparisons.Coverage(reference.Analysis, actual);
            var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.burst" && c.EffectId == 6714);
            Assert.Equal(EveOrdinaryEffectState.InactiveState, row.State); Assert.Null(row.Error);
            if (active)
            {
                Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
                Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
                Assert.Null(actual.Error.Declaration); Assert.Null(actual.Error.CoverageIndex);
            }
            else { Assert.Null(reference.Failure); Assert.Null(actual.Error); Assert.NotNull(actual.Plan); }
        });

    [Fact]
    public void Resistance2253_has_metadata_only_and_no_added_value_or_unit_gate()
        => new BurstJammerFixture().Check(f =>
        {
            f.Edit("typeDogma", f.Type, r =>
            {
                var a = r["dogmaAttributes"]!.AsArray();
                foreach (var v in a.Where(v => v!["attributeID"]!.GetValue<int>() == 2253).ToArray()) a.Remove(v);
            });
            f.Edit("dogmaAttributes", 2253, r => r["unitID"] = 105);
            var compared = BurstJammerComparisons.Compare(f);
            BurstJammerComparisons.NoTargetEdges(f, compared.Plan);
        });

    [Theory]
    [InlineData("missing")] [InlineData("number")] [InlineData("null")]
    public void Malformed_name_stays_at_raw_admission_not_fabricated_native_objects(string kind)
        => new BurstJammerFixture().Check(f =>
        {
            f.Admit(); var graph = BurstJammerSourceReference.Graph(f);
            var effect = JsonNode.Parse(BurstJammerSourceReference.Row(f, "dogmaEffects", 6714).GetRawText())!;
            if (kind == "missing") effect.AsObject().Remove("name");
            else effect["name"] = kind == "number" ? JsonValue.Create(1) : null;
            var old = Assert.Throws<EngineException>(() => EveStaticUtilityActivation.Validate(graph,
                graph.Items[1], JsonSerializer.SerializeToElement(effect), true));
            Assert.Equal(kind == "null" ? "STATIC_BURST_JAMMER_METADATA" : "STATIC_UTILITY_METADATA", old.Code);
            f.Edit("dogmaEffects", 6714, r =>
            {
                if (kind == "missing") r.Remove("name");
                else r["name"] = kind == "number" ? JsonValue.Create(1) : null;
            });
            f.Files.Seal(); var admitted = f.Files.Compile(); Assert.Null(admitted.Data);
            Assert.Equal(EveStaticDataFailure.Schema, admitted.Error!.Category);
            Assert.Equal("name", admitted.Error.Field); Assert.Equal(6714, admitted.Error.Id);
        });

    [Theory]
    [InlineData("1e309")] [InlineData("-1e309")]
    public void Nonfinite_raw_value_is_rejected_by_admission_and_frozen_source(string token)
        => new BurstJammerFixture().Check(f =>
        {
            f.Admit(); var graph = BurstJammerSourceReference.Graph(f);
            graph.Items[1].Attributes[238] = new(JsonDocument.Parse(token).RootElement.GetDouble(), "source");
            var error = Assert.Throws<EngineException>(() => EveStaticUtilityActivation.Validate(graph,
                graph.Items[1], BurstJammerSourceReference.Row(f, "dogmaEffects", 6714), true));
            Assert.Equal("STATIC_BURST_JAMMER_ATTRIBUTE", error.Code);
            f.Edit("typeDogma", f.Type, r => Attribute(r, 238)["value"] =
                JsonValue.Create(JsonDocument.Parse(token).RootElement));
            f.Files.Seal(); var admitted = f.Files.Compile(); Assert.Null(admitted.Data);
            Assert.Equal(EveStaticDataFailure.NonFinite, admitted.Error!.Category);
        });

    internal static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;
    internal static void Value(BurstJammerFixture f, int attribute, double value)
        => f.Edit("typeDogma", f.Type, r => Attribute(r, attribute)["value"] = value);

    internal static void Failure(BurstJammerFixture f, string code, string detail, int? attribute = null)
    {
        f.Admit(); var graph = BurstJammerSourceReference.Graph(f);
        var raw = BurstJammerSourceReference.Row(f, "dogmaEffects", 6714);
        var error = Assert.Throws<EngineException>(() =>
            EveStaticUtilityActivation.Validate(graph, graph.Items[1], raw, true));
        Assert.Equal(code, error.Code); Assert.Equal(detail, error.Message);
        Assert.Null(error.Details); Assert.Null(error.Issues);
        var actual = BurstJammerComparisons.Native(f); Assert.Null(actual.Plan);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.burst" && c.EffectId == 6714);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Null(row.TargetCount);
        var declaration = Assert.IsType<EveDeclarativeEffectError>(row.Error!.Declaration);
        Assert.Equal(code, row.Error.Code); Assert.Equal(code, declaration.Code);
        Assert.Equal(detail, declaration.Detail);
        Assert.Null(declaration.ModifierIndex);
        Assert.Equal(attribute is null ? "effects[6714]" : "module.burst/" + attribute, declaration.Path);
        Assert.Equal(attribute is null ? EveDeclarativeFailure.Effect : EveDeclarativeFailure.Source,
            declaration.Category);
        Assert.Contains(f.Data.Records, r => ReferenceEquals(r, declaration.Source));
        if (attribute is null) Assert.Same(row.EffectSource, declaration.Source);
        if (actual.StateDiagnostics.Count == 0)
        {
            Assert.Same(row.Error, actual.Error);
            Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error!.CoverageIndex);
        }
        var reference = f.Observe(); Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        BurstJammerComparisons.Coverage(reference.Analysis, actual); BurstJammerComparisons.Sources(f);
    }
}

internal static class BurstJammerSourceReference
{
    // Independent frozen EveFitting.Add input construction from actual controlled raw rows, not native values.
    internal static DogmaGraph Graph(BurstJammerFixture f)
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
             Item(f, f.Type, "module.burst", input["online"]!.GetValue<bool>(),
                 input["overheated"]!.GetValue<bool>())] };
        var native = f.Plan.Instances.Single(i => i.Id == "module.burst");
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

    private static DogmaItem Item(BurstJammerFixture f, int type, string id, bool online, bool hot)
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

    internal static JsonElement Row(BurstJammerFixture f, string table, int id)
        => Rows(f, table).Single(r => r.GetProperty("_key").GetInt32() == id);

    private static IEnumerable<JsonElement> Rows(BurstJammerFixture f, string table)
    {
        var rows = f.Files.Content.Where(p => Path.GetFileName(p.Key) == table + ".jsonl")
            .SelectMany(p => StaticDataFixture.Lines(p.Value)).Select(l => JsonDocument.Parse(l).RootElement);
        foreach (var group in rows.GroupBy(r => r.GetProperty("_key").GetInt32()))
        {
            Assert.All(group, r => Assert.Equal(group.First().GetRawText(), r.GetRawText()));
            yield return group.First();
        }
    }

}
