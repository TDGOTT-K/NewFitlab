using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Ecm;

public sealed class EcmBoundaryTests
{
    private const string Metadata = "ECM source metadata differs from admitted rules.";

    [Theory]
    [InlineData("name")] [InlineData("effectCategoryID")] [InlineData("dischargeAttributeID")]
    [InlineData("durationAttributeID")] [InlineData("rangeAttributeID")] [InlineData("falloffAttributeID")]
    [InlineData("distribution")] [InlineData("resistanceAttributeID")] [InlineData("isOffensive")]
    [InlineData("rangeChance")] [InlineData("electronicChance")] [InlineData("propulsionChance")]
    [InlineData("isAssistance")] [InlineData("disallowAutoRepeat")]
    public void Metadata_short_circuits_before_bad_2138_tail_and_inactive_values(string field)
        => new EcmFixture(active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 6470, row =>
            {
                if (field == "name") row[field] = "wrong-name";
                else if (field == "isOffensive") row[field] = false;
                else if (field.EndsWith("Chance") || field is "isAssistance" or "disallowAutoRepeat")
                    row[field] = true;
                else row[field] = 105;
            });
            f.Edit("dogmaAttributes", 2138, row => row["unitID"] = 1);
            Value(f, 238, -1);
            Failure(f, "EVE_ECM_METADATA", Metadata);
        });

    [Theory]
    [InlineData(2138)] [InlineData(238)] [InlineData(239)] [InlineData(240)] [InlineData(241)]
    [InlineData(6)] [InlineData(73)] [InlineData(54)] [InlineData(2044)]
    public void Exact_units_including_null_strength_units_are_required_before_inactive(int attribute)
        => new EcmFixture(active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, row => row["unitID"] = attribute is 54 or 2044 ? 2 : 1);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(2138)] [InlineData(238)] [InlineData(239)] [InlineData(240)] [InlineData(241)]
    [InlineData(6)] [InlineData(73)] [InlineData(54)] [InlineData(2044)]
    public void Missing_raw_inputs_cannot_use_official_definition_defaults(int attribute)
        => new EcmFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", f.Type, row => row["dogmaAttributes"]!.AsArray().Remove(Attribute(row, attribute)));
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(238)] [InlineData(239)] [InlineData(240)] [InlineData(241)]
    [InlineData(6)] [InlineData(73)] [InlineData(54)] [InlineData(2044)]
    public void Negative_values_keep_precise_strength_or_activation_errors(int attribute)
        => new EcmFixture(active: false).Check(f =>
        {
            Value(f, attribute, -1);
            Failure(f, "EVE_ECM_VALUE", attribute is >= 238 and <= 241
                ? "Negative ECM strength." : "Negative ECM activation input.", attribute);
        });

    [Theory]
    [InlineData(2138, 238)] [InlineData(238, 239)] [InlineData(239, 240)] [InlineData(240, 241)]
    [InlineData(241, 6)] [InlineData(6, 73)] [InlineData(73, 54)] [InlineData(54, 2044)]
    public void Earlier_attribute_failure_wins_over_later_bad_value(int first, int later)
        => new EcmFixture(active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", first, row => row["unitID"] = first is 54 or 2044 ? 2 : 1);
            Value(f, later, -1);
            AttributeFailure(f, first);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Tail_ATTR_before_wrong_resistance_METADATA_is_precise(bool badUnit)
        => new EcmFixture(active: false).Check(f =>
        {
            Value(f, 2138, 2112); Value(f, 238, -1);
            if (badUnit)
            {
                f.Edit("dogmaAttributes", 2138, row => row["unitID"] = 1);
                AttributeFailure(f, 2138);
            }
            else Failure(f, "EVE_ECM_METADATA", Metadata);
        });

    [Theory]
    [InlineData("group")] [InlineData("default")] [InlineData("direct-skill")] [InlineData("modifierInfo")]
    public void Binding_requires_real_family_default_and_direct_basic_skill(string field)
        => new EcmFixture(active: false).Check(f =>
        {
            if (field == "group") f.Edit("types", f.Type, row => row["groupID"] = 290);
            else if (field == "default") f.Edit("typeDogma", f.Type, row => row["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 6470)!["isDefault"] = false);
            else if (field == "direct-skill") f.Edit("typeDogma", f.Type,
                row => Attribute(row, 182)["value"] = 3310d);
            else f.Edit("dogmaEffects", 6470, row => row[field] = new JsonArray(
                EffectFixture.Modifier(from: 238, target: 238)));
            Failure(f, "EVE_ECM_METADATA", Metadata);
        });

    [Fact]
    public void Empty_modifier_array_retains_full_success_contract()
        => new EcmFixture(active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 6470, row => row["modifierInfo"] = new JsonArray());
            var (_, plan, _) = EcmComparisons.Compare(f); EcmComparisons.NoTargetEdges(f, plan);
        });

    [Fact]
    public void Missing_training_wins_before_source_metadata_but_keeps_both_diagnostics()
        => new EcmFixture().Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("3427");
            f.Edit("dogmaEffects", 6470, row => row["distribution"] = 105);
            f.Admit(); var reference = f.Observe(); var actual = EcmComparisons.Native(f);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            EcmComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("EVE_ECM_METADATA", Assert.Single(actual.Coverage,
                row => row.SourceId == "module.ecm" && row.EffectId == 6470).Error!.Code);
        });

    [Fact]
    public void Active_state_rejection_precedes_source_metadata_refusal()
        => new EcmFixture().Check(f =>
        {
            f.Edit("typeDogma", f.Type, row => row["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 6470)!["isDefault"] = false);
            f.Edit("dogmaEffects", 6470, row => row["distribution"] = 105);
            f.Admit(); var reference = f.Observe(); var actual = EcmComparisons.Native(f);
            Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            EcmComparisons.Coverage(reference.Analysis, actual);
        });

    [Fact]
    public void Zero_cycle_is_legal_Validate_but_public_Project_refuses_its_activation()
        => new EcmFixture(active: false).Check(f =>
        {
            Value(f, 73, 0); f.Admit();
            var store = f.Store(); var module = RawModule(store, f);
            var graph = new DogmaGraph { Definitions = EveDogmaAttributes.Load(store).ToDictionary(p => p.Key,
                p => p.Value), Items = [module] };
            EveEcm.Validate(graph, module, store.Read("dogmaEffects", 6470), true);
            var input = Wire.Parse<EveFitRequest>(System.Text.Encoding.UTF8.GetString(f.Input));
            foreach (var compile in new[] { false, true })
            {
                var engine = new EveFitting(store, useAnalysisCache: false);
                var error = Assert.Throws<EngineException>(() =>
                {
                    if (compile) engine.Compile(input); else engine.Analyze(input);
                });
                Assert.Equal("EVE_ECM_VALUE", error.Code);
                Assert.Equal("Unsupported ECM activation input.", error.Message);
                Assert.Null(error.Details); Assert.Null(error.Issues);
            }
            var result = EcmComparisons.Native(f); Assert.Null(result.Error); Assert.NotNull(result.Plan);
            EcmComparisons.NoTargetEdges(f, result.Plan);
        });

    private static DogmaItem RawModule(NEngine.Core.Data.SdeStore store, EcmFixture f)
    {
        var dogma = store.Read("typeDogma", f.Type); var type = store.Read("types", f.Type);
        var group = store.Read("groups", type.GetProperty("groupID").GetInt32());
        var values = dogma.GetProperty("dogmaAttributes").EnumerateArray().ToDictionary(
            a => a.GetProperty("attributeID").GetInt32(), a => a.GetProperty("value").GetDouble());
        var required = new Dictionary<int, int>();
        foreach (var (id, level) in new[] { (182, 277), (183, 278), (184, 279),
            (1285, 1286), (1289, 1287), (1290, 1288) })
            if (values.TryGetValue(id, out var skill) && skill != 0) required.Add((int)skill, (int)values[level]);
        return new() { Id = "module.ecm", TypeId = f.Type, GroupId = type.GetProperty("groupID").GetInt32(),
            CategoryId = group.GetProperty("categoryID").GetInt32(),
            OwnerId = "pilot", ShipId = "ship", RequiredSkills = required,
            Attributes = values.ToDictionary(p => p.Key, p => new DogmaValue(p.Value, "explicit_sde")) };
    }

    [Fact]
    public void Unrecognized_empty_declaration_and_public_generic_adapter_stay_rejected()
    {
        var files = EffectFixture.Control(999998, []);
        var rows = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("typeDogma")])
            .Select(line => JsonNode.Parse(line)!.AsObject()).ToArray();
        rows.Single(row => row["_key"]!.GetValue<int>() == 20)["dogmaEffects"] = new JsonArray(
            new JsonObject { ["effectID"] = 999998, ["isDefault"] = true });
        InstanceFixture.Rows(files, "typeDogma", rows);
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", result.Error!.Code);
        var row = Assert.Single(result.Coverage, c => c.SourceId == "module.a" && c.EffectId == 999998);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Null(row.TargetCount);
        Assert.Same(result.Error, row.Error);
        Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == 999998).Record, row.EffectSource);
        var generic = EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, "module.a", 999998);
        Assert.Null(generic.Error); Assert.Equal(EveDeclarativeEffectState.RequiresAdapter,
            generic.Expansion!.State); Assert.Empty(generic.Expansion.Edges);
    }

    internal static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static void Value(EcmFixture f, int attribute, double value)
        => f.Edit("typeDogma", f.Type, row => Attribute(row, attribute)["value"] = value);

    private static void AttributeFailure(EcmFixture f, int attribute)
        => Failure(f, "EVE_ECM_ATTRIBUTE", "Explicit ECM attribute required: module.ecm/" + attribute, attribute);

    private static void Failure(EcmFixture f, string code, string detail, int? attribute = null)
    {
        f.Admit(); var reference = f.Observe(); var actual = EcmComparisons.Native(f);
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        Assert.Null(actual.Plan); Assert.Equal(code, actual.Error!.Code);
        EcmComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.ecm" && c.EffectId == 6470);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Null(row.TargetCount);
        Assert.Same(actual.Error, row.Error); Assert.Equal(actual.Coverage.ToList().IndexOf(row),
            actual.Error.CoverageIndex); Assert.Equal(EveOrdinaryEffectFailure.Declaration, actual.Error.Category);
        var declaration = Assert.IsType<EveDeclarativeEffectError>(actual.Error.Declaration);
        Assert.Equal(code, declaration.Code); Assert.Equal(detail, declaration.Detail);
        Assert.Equal(attribute is null ? "effects[6470]" : "module.ecm/" + attribute, declaration.Path);
        Assert.Null(declaration.ModifierIndex); Assert.NotNull(declaration.Source);
        Assert.Equal(attribute is null ? EveDeclarativeFailure.Effect : EveDeclarativeFailure.Source,
            declaration.Category);
        EcmComparisons.Sources(f);
    }
}
