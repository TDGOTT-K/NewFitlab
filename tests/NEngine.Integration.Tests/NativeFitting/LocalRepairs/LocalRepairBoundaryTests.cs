using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.LocalRepairs;

public sealed class LocalRepairBoundaryTests
{
    private const string Metadata = "Repair effect metadata or module family differs from the verified binding.";
    private const string HullSignature = "Hull repair effect signature differs from the reviewed source.";

    [Theory]
    [InlineData(399, "durationAttributeID")] [InlineData(523, "dischargeAttributeID")]
    [InlineData(524, "durationAttributeID")] [InlineData(399, "rangeAttributeID")]
    [InlineData(523, "falloffAttributeID")] [InlineData(524, "resistanceAttributeID")]
    [InlineData(399, "fittingUsageChanceAttributeID")] [InlineData(523, "modifierInfo")]
    [InlineData(524, "modifierInfo")]
    public void Metadata_gate_precedes_inactive_and_attribute_gates(int type, string field)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
                r[field] = field == "modifierInfo"
                    ? new JsonArray(EffectFixture.Modifier(from: f.Amount, target: 9)) : JsonValue.Create(999));
            // A declared modifier gives the frozen partial-output path a known dependency set.
            // Keep its repair payload valid so the later unconditional Project call cannot mask Validate.
            if (field != "modifierInfo")
                f.Edit("typeDogma", type, r => Attribute(r, f.Amount)["value"] = -1d);
            Failure(f, "EVE_REPAIR_METADATA", Metadata);
        });

    [Theory]
    [InlineData("name")] [InlineData("guid")]
    public void Hull_exact_signature_is_first_even_with_other_invalid_metadata(string field)
        => new LocalRepairFixture(524, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 26, r => { r[field] = "wrong-hull"; r["durationAttributeID"] = 999; });
            Failure(f, "EVE_REPAIR_METADATA", HullSignature);
        });

    [Theory]
    [InlineData(399)] [InlineData(523)]
    public void Shield_and_armor_do_not_invent_hull_name_guid_guard(int type)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => { r["name"] = "renamed-local"; r["guid"] = "other-guid"; });
            var (reference, plan, _) = LocalRepairComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); LocalRepairComparisons.NoRepairEdges(f, plan);
        });

    [Theory]
    [InlineData(399)] [InlineData(523)] [InlineData(524)]
    public void Empty_modifier_array_is_legal(int type)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["modifierInfo"] = new JsonArray());
            var (reference, plan, _) = LocalRepairComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); LocalRepairComparisons.NoRepairEdges(f, plan);
        });

    [Theory]
    [InlineData(399, 68)] [InlineData(399, 73)] [InlineData(399, 6)]
    [InlineData(523, 84)] [InlineData(523, 73)] [InlineData(523, 6)]
    [InlineData(524, 83)] [InlineData(524, 73)] [InlineData(524, 6)]
    public void Every_explicit_attribute_unit_is_required_even_when_inactive(int type, int attribute)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = 1);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(399, 68)] [InlineData(399, 73)] [InlineData(399, 6)]
    [InlineData(523, 84)] [InlineData(523, 73)] [InlineData(523, 6)]
    [InlineData(524, 83)] [InlineData(524, 73)] [InlineData(524, 6)]
    public void Missing_explicit_attribute_is_not_replaced_by_definition_default(int type, int attribute)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, attribute)));
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(399, 68)] [InlineData(399, 73)] [InlineData(399, 6)]
    [InlineData(523, 84)] [InlineData(523, 73)] [InlineData(523, 6)]
    [InlineData(524, 83)] [InlineData(524, 73)] [InlineData(524, 6)]
    public void Negative_amount_duration_and_capacitor_are_rejected(int type, int attribute)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = -1d);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(399, 68)] [InlineData(399, 73)]
    [InlineData(523, 84)] [InlineData(523, 73)]
    [InlineData(524, 83)] [InlineData(524, 73)]
    public void Amount_and_duration_are_strictly_positive(int type, int attribute)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = 0d);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(399)] [InlineData(523)] [InlineData(524)]
    public void Zero_capacitor_is_legal_and_has_no_static_repair_edges(int type)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, 6)["value"] = 0d);
            var (reference, plan, _) = LocalRepairComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); LocalRepairComparisons.NoRepairEdges(f, plan);
        });

    [Theory]
    [InlineData(399)] [InlineData(523)] [InlineData(524)]
    public void Amount_is_first_of_three_invalid_attributes(int type)
        => new LocalRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r =>
            {
                Attribute(r, f.Amount)["value"] = -1d; Attribute(r, 73)["value"] = -2d;
                Attribute(r, 6)["value"] = -3d;
            });
            AttributeFailure(f, f.Amount);
        });

    [Theory]
    [InlineData(399)] [InlineData(523)] [InlineData(524)]
    public void Missing_basic_prerequisite_retains_complete_ordered_diagnostics(int type)
        => new LocalRepairFixture(type).Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove(f.Effect == 4 ? "3416" : "3393");
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            LocalRepairComparisons.Coverage(reference.Analysis, actual);
            Assert.NotEmpty(actual.SkillDiagnostics);
        });

    [Fact]
    public void Invalid_state_has_priority_over_repair_validation()
        => new LocalRepairFixture(active: true).Check(f =>
        {
            f.Edit("typeDogma", 399, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 4)!["isDefault"] = false);
            f.Edit("dogmaEffects", 4, r => r["durationAttributeID"] = 999);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            LocalRepairComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        });

    [Fact]
    public void Wrong_effect_category_is_rejected_before_local_validation()
        => new LocalRepairFixture(active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 4, r => { r["effectCategoryID"] = 3; r["durationAttributeID"] = 999; });
            Failure(f, "EVE_REPAIR_METADATA", Metadata);
        });

    [Fact]
    public void Changed_source_binding_rejects_before_any_coverage()
        => new LocalRepairFixture().Check(f =>
        {
            f.Admit(); var changed = new LocalRepairFixture();
            changed.Edit("typeDogma", 399, r => Attribute(r, 68)["value"] = 27d); changed.Admit();
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, changed.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("DATA_BINDING", actual.Error!.Code);
            Assert.Empty(actual.Coverage); Assert.Empty(actual.SemanticBindings);
        });

    private static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static void AttributeFailure(LocalRepairFixture f, int attribute)
    {
        var unit = attribute == 73 ? 101 : attribute == 6 ? 114 : 113;
        Failure(f, "EVE_REPAIR_ATTRIBUTE", $"Explicit valid module.rep/{attribute} with unit {unit} required.");
        Assert.Equal("module.rep/" + attribute, f.Actual!.Error!.Declaration!.Path);
        Assert.NotEmpty(f.Actual.Error.Declaration.Source!.Sources);
    }

    private static void Failure(LocalRepairFixture f, string code, string? detail)
    {
        f.Admit(); var reference = f.Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        Assert.Null(actual.Plan); Assert.Equal(code, actual.Error!.Code);
        if (detail is not null) Assert.Equal(detail, actual.Error.Declaration!.Detail);
        LocalRepairComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.rep" && c.EffectId == f.Effect);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Equal(code, row.Error!.Code);
        Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
        Assert.NotEmpty(row.EffectSource.Sources);
    }
}
