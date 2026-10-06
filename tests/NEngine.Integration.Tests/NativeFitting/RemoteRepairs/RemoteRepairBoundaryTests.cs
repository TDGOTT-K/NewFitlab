using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.RemoteRepairs;

public sealed class RemoteRepairBoundaryTests
{
    private const string Metadata = "Repair effect metadata or module family differs from the verified binding.";
    private const string HullSignature = "Hull repair effect signature differs from the reviewed source.";

    public static IEnumerable<object[]> RequiredAttributes()
    {
        foreach (var (type, amount) in new[] { (3586, 68), (11355, 84), (27932, 83) })
            foreach (var attribute in new[] { amount, 73, 6, 54, 2044 }) yield return [type, attribute];
    }

    [Theory]
    [InlineData(3586, "durationAttributeID")] [InlineData(11355, "dischargeAttributeID")]
    [InlineData(27932, "durationAttributeID")] [InlineData(3586, "rangeAttributeID")]
    [InlineData(11355, "falloffAttributeID")] [InlineData(27932, "resistanceAttributeID")]
    [InlineData(3586, "fittingUsageChanceAttributeID")] [InlineData(11355, "rangeChance")]
    [InlineData(3586, "effectCategoryID")] [InlineData(11355, "effectCategoryID")]
    [InlineData(27932, "effectCategoryID")]
    public void Exact_remote_metadata_precedes_inactive_and_invalid_payload(int type, string field)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r[field] = field == "rangeChance"
                ? JsonValue.Create(true) : JsonValue.Create(999));
            f.Edit("typeDogma", type, r => Attribute(r, f.Amount)["value"] = -1d);
            Failure(f, "EVE_REPAIR_METADATA", Metadata);
        });

    [Theory]
    [InlineData("name")] [InlineData("guid")]
    public void Hull_signature_is_first_even_with_other_bad_metadata(string field)
        => new RemoteRepairFixture(27932, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 6185, r => { r[field] = "wrong-hull"; r["durationAttributeID"] = 999; });
            Failure(f, "EVE_REPAIR_METADATA", HullSignature);
        });

    [Theory]
    [InlineData(3586)] [InlineData(11355)]
    public void Shield_and_armor_do_not_invent_a_hull_signature_guard(int type)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => { r["name"] = "renamed-remote"; r["guid"] = "other-guid"; });
            var (reference, plan, _) = RemoteRepairComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); RemoteRepairComparisons.NoRepairEdges(f, plan);
        });

    [Theory]
    [InlineData(3586, true)] [InlineData(11355, true)] [InlineData(27932, true)]
    [InlineData(3586, false)] [InlineData(11355, false)] [InlineData(27932, false)]
    public void Empty_modifiers_are_legal_and_schema_valid_nonempty_modifiers_are_rejected(int type, bool empty)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["modifierInfo"] = empty ? new JsonArray()
                : new JsonArray(EffectFixture.Modifier(from: f.Amount, target: 9)));
            if (empty)
            {
                var (_, plan, _) = RemoteRepairComparisons.Compare(f);
                RemoteRepairComparisons.NoRepairEdges(f, plan);
            }
            else Failure(f, "EVE_REPAIR_METADATA", Metadata);
        });

    [Theory]
    [MemberData(nameof(RequiredAttributes))]
    public void All_five_units_are_required_before_inactive(int type, int attribute)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = attribute is 54 or 2044 ? 2 : 1);
            AttributeFailure(f, attribute);
            Assert.Same(f.Plan.Definitions.Single(d => d.Record.Id == attribute).Record,
                f.Actual!.Error!.Declaration!.Source);
        });

    [Theory]
    [MemberData(nameof(RequiredAttributes))]
    public void Missing_values_cannot_use_definition_defaults(int type, int attribute)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, attribute)));
            AttributeFailure(f, attribute);
        });

    [Theory]
    [MemberData(nameof(RequiredAttributes))]
    public void Negative_inputs_are_rejected_with_original_message(int type, int attribute)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = -1d);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [MemberData(nameof(RequiredAttributes))]
    public void Value_failure_precedes_unit_and_retains_actual_input_source(int type, int attribute)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = -1d);
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = attribute is 54 or 2044 ? 2 : 1);
            AttributeFailure(f, attribute);
            Assert.Same(f.Plan.Instances.Single(i => i.Id == "module.rep").Attributes[attribute].Source,
                f.Actual!.Error!.Declaration!.Source);
        });

    [Theory]
    [InlineData(3586, 68)] [InlineData(3586, 73)]
    [InlineData(11355, 84)] [InlineData(11355, 73)]
    [InlineData(27932, 83)] [InlineData(27932, 73)]
    public void Amount_and_duration_are_strictly_positive(int type, int attribute)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = 0d);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(3586, 6)] [InlineData(3586, 54)] [InlineData(3586, 2044)]
    [InlineData(11355, 6)] [InlineData(11355, 54)] [InlineData(11355, 2044)]
    [InlineData(27932, 6)] [InlineData(27932, 54)] [InlineData(27932, 2044)]
    public void Zero_cost_range_and_falloff_are_legal_source_inputs(int type, int attribute)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = 0d);
            var (reference, plan, _) = RemoteRepairComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); RemoteRepairComparisons.NoRepairEdges(f, plan);
        });

    [Theory]
    [InlineData(3586, 68, 73)] [InlineData(3586, 73, 6)]
    [InlineData(3586, 6, 54)] [InlineData(3586, 54, 2044)]
    [InlineData(11355, 84, 73)] [InlineData(11355, 73, 6)]
    [InlineData(11355, 6, 54)] [InlineData(11355, 54, 2044)]
    [InlineData(27932, 83, 73)] [InlineData(27932, 73, 6)]
    [InlineData(27932, 6, 54)] [InlineData(27932, 54, 2044)]
    public void Ordered_attribute_failure_stops_before_the_later_failure(int type, int first, int later)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r =>
            {
                Attribute(r, first)["value"] = -1d;
                r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, later));
            });
            AttributeFailure(f, first);
        });

    [Theory]
    [InlineData(3586)] [InlineData(11355)] [InlineData(27932)]
    public void Missing_real_basic_skill_retains_global_priority_and_all_diagnostics(int type)
        => new RemoteRepairFixture(type).Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove(f.Skill.ToString());
            f.Edit("dogmaEffects", f.Effect, r => r["durationAttributeID"] = 999);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            RemoteRepairComparisons.Coverage(reference.Analysis, actual);
            Assert.NotEmpty(actual.SkillDiagnostics);
        });

    [Fact]
    public void Invalid_active_state_precedes_repair_validation()
        => new RemoteRepairFixture().Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == f.Effect)!["isDefault"] = false);
            f.Edit("dogmaEffects", f.Effect, r => r["durationAttributeID"] = 999);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            RemoteRepairComparisons.Coverage(reference.Analysis, actual);
        });

    [Fact]
    public void Changed_data_binding_has_no_coverage_or_plan()
        => new RemoteRepairFixture().Check(f =>
        {
            f.Admit(); var changed = new RemoteRepairFixture();
            changed.Edit("typeDogma", changed.Type, r => Attribute(r, 68)["value"] = 72d); changed.Admit();
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, changed.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("DATA_BINDING", actual.Error!.Code);
            Assert.Empty(actual.Coverage); Assert.Empty(actual.SemanticBindings);
        });

    private static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static void AttributeFailure(RemoteRepairFixture f, int attribute)
    {
        var unit = attribute == 73 ? 101 : attribute == 6 ? 114 : attribute is 54 or 2044 ? 1 : 113;
        Failure(f, "EVE_REPAIR_ATTRIBUTE", $"Explicit valid module.rep/{attribute} with unit {unit} required.");
        Assert.Equal("module.rep/" + attribute, f.Actual!.Error!.Declaration!.Path);
    }

    private static void Failure(RemoteRepairFixture f, string code, string detail)
    {
        f.Admit(); var reference = f.Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        Assert.Null(actual.Plan); Assert.Equal(code, actual.Error!.Code);
        Assert.Equal(detail, actual.Error.Declaration!.Detail);
        RemoteRepairComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.rep" && c.EffectId == f.Effect);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Equal(code, row.Error!.Code);
        Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
        Assert.Same(f.Data.Effects.Single(e => e.Record.Id == f.Effect).Record, row.EffectSource);
        Assert.NotEmpty(actual.Error.Declaration.Source!.Sources);
    }
}
