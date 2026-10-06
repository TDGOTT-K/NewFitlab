using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.TargetedEwar;

public sealed class TargetedEwarBoundaryTests
{
    private const string Metadata = "Targeted effect metadata differs from the current verified source binding.";
    private const string Resistance =
        "Module must name the verified target resistance attribute via remoteResistanceID.";

    [Theory]
    [InlineData(526, "name")] [InlineData(526, "durationAttributeID")]
    [InlineData(526, "dischargeAttributeID")] [InlineData(526, "rangeAttributeID")]
    [InlineData(526, "falloffAttributeID")] [InlineData(526, "distribution")]
    [InlineData(526, "rangeChance")] [InlineData(526, "electronicChance")]
    [InlineData(526, "propulsionChance")] [InlineData(526, "isAssistance")]
    [InlineData(526, "isOffensive")] [InlineData(526, "resistanceAttributeID")]
    [InlineData(526, "fittingUsageChanceAttributeID")]
    [InlineData(12709, "name")] [InlineData(12709, "durationAttributeID")]
    [InlineData(12709, "dischargeAttributeID")] [InlineData(12709, "rangeAttributeID")]
    [InlineData(12709, "falloffAttributeID")] [InlineData(12709, "distribution")]
    [InlineData(12709, "rangeChance")] [InlineData(12709, "electronicChance")]
    [InlineData(12709, "propulsionChance")] [InlineData(12709, "isAssistance")]
    [InlineData(12709, "isOffensive")]
    [InlineData(41040, "name")] [InlineData(41040, "durationAttributeID")]
    [InlineData(41040, "rangeChance")] [InlineData(41040, "distribution")]
    public void Exact_metadata_precedes_inactive_attribute_and_resistance_gates(int type, string field)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                if (field == "name") r[field] = "wrong-name";
                else if (field is "rangeChance" or "electronicChance" or "propulsionChance" or "isAssistance")
                    r[field] = true;
                else if (field == "isOffensive") r[field] = false;
                else r[field] = 999;
            });
            f.Edit("typeDogma", type, r =>
            {
                Attribute(r, 6)["value"] = -1d; Attribute(r, 2138)["value"] = 2116d;
            });
            Failure(f, "EVE_EWAR_METADATA", Metadata);
        });

    [Theory]
    [InlineData(526, 20)] [InlineData(526, 6)] [InlineData(526, 73)]
    [InlineData(526, 54)] [InlineData(526, 2044)] [InlineData(526, 2138)]
    [InlineData(12709, 554)] [InlineData(12709, 6)] [InlineData(12709, 73)]
    [InlineData(12709, 54)] [InlineData(12709, 2044)] [InlineData(12709, 2138)]
    [InlineData(41040, 20)] [InlineData(41040, 6)] [InlineData(41040, 73)]
    [InlineData(41040, 54)] [InlineData(41040, 2044)] [InlineData(41040, 2138)]
    public void All_six_units_are_required_before_inactive(int type, int attribute)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = attribute is 54 or 2044 ? 2 : 1);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(526, 20)] [InlineData(526, 6)] [InlineData(526, 73)]
    [InlineData(526, 54)] [InlineData(526, 2044)] [InlineData(526, 2138)]
    [InlineData(12709, 554)] [InlineData(12709, 6)] [InlineData(12709, 73)]
    [InlineData(12709, 54)] [InlineData(12709, 2044)] [InlineData(12709, 2138)]
    [InlineData(41040, 20)] [InlineData(41040, 6)] [InlineData(41040, 73)]
    [InlineData(41040, 54)] [InlineData(41040, 2044)] [InlineData(41040, 2138)]
    public void Missing_explicit_inputs_cannot_use_definition_defaults(int type, int attribute)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, attribute)));
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(526, 6)] [InlineData(526, 73)] [InlineData(526, 54)]
    [InlineData(526, 2044)] [InlineData(526, 2138)]
    [InlineData(12709, 6)] [InlineData(12709, 73)] [InlineData(12709, 54)]
    [InlineData(12709, 2044)] [InlineData(12709, 2138)]
    [InlineData(41040, 6)] [InlineData(41040, 73)] [InlineData(41040, 54)]
    [InlineData(41040, 2044)] [InlineData(41040, 2138)]
    public void Negative_activation_range_and_remote_resistance_inputs_are_rejected(int type, int attribute)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = -1d);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(526)] [InlineData(12709)] [InlineData(41040)]
    public void Zero_cycle_is_rejected_before_remote_resistance(int type)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r =>
            {
                Attribute(r, 73)["value"] = 0d; Attribute(r, 2138)["value"] = 2116d;
            });
            AttributeFailure(f, 73);
        });

    [Theory]
    [InlineData(526)] [InlineData(12709)] [InlineData(41040)]
    public void Strength_unit_is_first_of_multiple_attribute_failures(int type)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", f.Strength, r => r["unitID"] = 1);
            f.Edit("typeDogma", type, r =>
            {
                Attribute(r, 6)["value"] = -1d; Attribute(r, 73)["value"] = -1d;
                Attribute(r, 2138)["value"] = 2116d;
            });
            AttributeFailure(f, f.Strength);
        });

    [Theory]
    [InlineData(526, false)] [InlineData(526, true)]
    [InlineData(12709, false)] [InlineData(12709, true)]
    [InlineData(41040, false)] [InlineData(41040, true)]
    public void Exact_resistance_indirection_and_target_definition_unit_are_required(int type, bool unit)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            if (unit) f.Edit("dogmaAttributes", f.Resistance, r => r["unitID"] = 1);
            else f.Edit("typeDogma", type, r => Attribute(r, 2138)["value"] = 2116d);
            Failure(f, "EVE_EWAR_RESISTANCE", Resistance);
            Assert.Equal("module.ewar/2138", f.Actual!.Error!.Declaration!.Path);
        });

    [Theory]
    [InlineData(526)] [InlineData(12709)] [InlineData(41040)]
    public void Nonempty_schema_valid_modifiers_are_rejected(int type)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["modifierInfo"] =
                new JsonArray(EffectFixture.Modifier(from: f.Strength, target: 9)));
            Failure(f, "EVE_EWAR_METADATA", Metadata);
        });

    [Theory]
    [InlineData(526)] [InlineData(12709)] [InlineData(41040)]
    public void Empty_modifier_array_is_legal(int type)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["modifierInfo"] = new JsonArray());
            var (reference, plan, _) = TargetedEwarComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); TargetedEwarComparisons.NoTargetEdges(f, plan);
        });

    [Theory]
    [InlineData(526)] [InlineData(12709)] [InlineData(41040)]
    public void Basic_skill_must_be_directly_named_by_the_module(int type)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaAttributes"]!.AsArray()
                .Single(a => a!["value"]!.GetValue<double>() == f.Skill)!["value"] = 3310d);
            Failure(f, "EVE_EWAR_METADATA", Metadata);
        });

    [Theory]
    [InlineData(526)] [InlineData(12709)] [InlineData(41040)]
    public void Missing_training_retains_global_skill_priority_and_full_diagnostics(int type)
        => new TargetedEwarFixture(type).Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove(f.Skill.ToString());
            f.Edit("dogmaEffects", f.Effect, r => r["distribution"] = 999);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            TargetedEwarComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("EVE_EWAR_METADATA", Assert.Single(actual.Coverage,
                c => c.SourceId == "module.ewar" && c.EffectId == f.Effect).Error!.Code);
        });

    [Fact]
    public void Ambiguous_active_state_precedes_metadata_refusal()
        => new TargetedEwarFixture().Check(f =>
        {
            f.Edit("typeDogma", 526, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 6426)!["isDefault"] = false);
            f.Edit("dogmaEffects", 6426, r => r["distribution"] = 999);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            TargetedEwarComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        });

    [Fact]
    public void Changed_data_binding_rejects_before_any_effect_coverage()
        => new TargetedEwarFixture().Check(f =>
        {
            f.Admit(); var changed = new TargetedEwarFixture();
            changed.Edit("typeDogma", 526, r => Attribute(r, 20)["value"] = -51d); changed.Admit();
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, changed.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("DATA_BINDING", actual.Error!.Code);
            Assert.Empty(actual.Coverage); Assert.Empty(actual.SemanticBindings);
        });

    [Fact]
    public void Natural_grappler_on_Rifter_preserves_source_declared_hull_restriction()
        => new TargetedEwarFixture(41040, ship: 587).Check(f =>
        {
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("HULL_RESTRICTION", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            TargetedEwarComparisons.CoverageRows(reference.Analysis, actual);
            var errors = actual.HullValidation!.Diagnostics;
            Assert.Equal(reference.Analysis.Errors.Select(e => (e.Code, e.Message, e.InstanceId)),
                errors.Select(e => (e.Code, e.Message, (string?)e.InstanceId)));
            for (var i = 0; i < errors.Count; i++)
            {
                var old = reference.Analysis.Errors[i].Details!; var expected = errors[i].Details;
                Assert.Equal(old.FieldPath, expected.FieldPath); Assert.Equal(old.TypeId, expected.TypeId);
                Assert.Equal(old.InstanceId, expected.InstanceId); Assert.Equal(old.ResourceId, expected.ResourceId);
                EveStaticData.StaticDataFixture.Bits(old.Used, expected.Used);
                EveStaticData.StaticDataFixture.Bits(old.Limit, expected.Limit);
                Assert.Equal(old.SkillTypeId, expected.SkillTypeId);
                Assert.Equal(old.Dependencies, expected.Dependencies);
                Assert.Same(f.Plan.Instances.Single(m => m.Id == "module.ewar"), errors[i].Origin.Module);
            }
        });

    internal static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static void AttributeFailure(TargetedEwarFixture f, int attribute)
    {
        var unit = attribute == f.Strength ? 124 : attribute == 6 ? 114 : attribute == 73 ? 101
            : attribute == 2138 ? 119 : 1;
        Failure(f, "EVE_EWAR_ATTRIBUTE", $"Explicit module.ewar/{attribute} with unit {unit} required.");
        Assert.Equal("module.ewar/" + attribute, f.Actual!.Error!.Declaration!.Path);
    }

    private static void Failure(TargetedEwarFixture f, string code, string detail)
    {
        f.Admit(); var reference = f.Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        Assert.Null(actual.Plan); Assert.Equal(code, actual.Error!.Code);
        Assert.Equal(detail, actual.Error.Declaration!.Detail);
        TargetedEwarComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.ewar" && c.EffectId == f.Effect);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Equal(code, row.Error!.Code);
        Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
        Assert.Same(f.Data.Effects.Single(e => e.Record.Id == f.Effect).Record, row.EffectSource);
        Assert.NotEmpty(actual.Error.Declaration.Source!.Sources);
    }
}
