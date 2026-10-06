using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.RemoteSensorBoost;

public sealed class RemoteSensorBoostBoundaryTests
{
    private const string Metadata = "Remote sensor source metadata differs from admitted rules.";

    [Theory]
    [InlineData("name")] [InlineData("dischargeAttributeID")] [InlineData("durationAttributeID")]
    [InlineData("rangeAttributeID")] [InlineData("falloffAttributeID")] [InlineData("distribution")]
    [InlineData("isAssistance")] [InlineData("rangeChance")] [InlineData("electronicChance")]
    [InlineData("propulsionChance")] [InlineData("isOffensive")] [InlineData("disallowAutoRepeat")]
    [InlineData("resistanceAttributeID")]
    public void Metadata_short_circuits_before_tail_and_inactive_attributes(string field)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 6427, r =>
            {
                if (field == "name") r[field] = "wrong-name";
                else if (field == "isAssistance") r[field] = false;
                else if (field.EndsWith("Chance") || field is "isOffensive" or "disallowAutoRepeat") r[field] = true;
                else r[field] = 999;
            });
            f.Edit("dogmaAttributes", 2138, r => r["unitID"] = 1);
            f.Edit("typeDogma", f.Type, r => Attribute(r, 6)["value"] = -1d);
            Failure(f, "EVE_SENSOR_BOOST_METADATA", Metadata);
        });

    [Theory]
    [InlineData(2138)] [InlineData(1798)] [InlineData(309)] [InlineData(566)]
    [InlineData(1030)] [InlineData(1028)] [InlineData(1029)] [InlineData(1027)]
    [InlineData(6)] [InlineData(73)] [InlineData(54)] [InlineData(2044)]
    public void Every_unit_is_required_before_inactive(int attribute)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = attribute is 54 or 2044 ? 2 : 1);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(2138)] [InlineData(1798)] [InlineData(309)] [InlineData(566)]
    [InlineData(1030)] [InlineData(1028)] [InlineData(1029)] [InlineData(1027)]
    [InlineData(6)] [InlineData(73)] [InlineData(54)] [InlineData(2044)]
    public void Missing_explicit_inputs_cannot_use_definition_defaults(int attribute)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, attribute)));
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(6)] [InlineData(73)] [InlineData(54)] [InlineData(2044)]
    public void Negative_activation_inputs_are_exact_value_failures(int attribute)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => Attribute(r, attribute)["value"] = -1d);
            Failure(f, "EVE_SENSOR_BOOST_VALUE", "Negative sensor boost activation input.");
            Assert.Equal("module.boost/" + attribute, f.Actual!.Error!.Declaration!.Path);
        });

    [Theory]
    [InlineData(2138, false)] [InlineData(2138, true)]
    [InlineData(1798, false)] [InlineData(1798, true)]
    public void Tail_attribute_errors_and_finite_wrong_values_preserve_short_circuit(int attribute, bool unit)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            if (unit) f.Edit("dogmaAttributes", attribute, r => r["unitID"] = 1);
            else f.Edit("typeDogma", f.Type, r => Attribute(r, attribute)["value"] = 2d);
            var later = attribute == 2138 ? 1798 : 309;
            f.Edit("dogmaAttributes", later, r => r["unitID"] = 1);
            if (unit) AttributeFailure(f, attribute);
            else Failure(f, "EVE_SENSOR_BOOST_METADATA", Metadata);
        });

    [Theory]
    [InlineData(309, 566)] [InlineData(566, 1030)] [InlineData(1030, 1028)]
    [InlineData(1028, 1029)] [InlineData(1029, 1027)] [InlineData(1027, 6)]
    [InlineData(6, 73)] [InlineData(73, 54)] [InlineData(54, 2044)]
    public void Frozen_channel_and_activation_first_error_order_is_preserved(int first, int later)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", first, r => r["unitID"] = first is 54 or 2044 ? 2 : 1);
            f.Edit("typeDogma", f.Type, r => r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, later)));
            AttributeFailure(f, first);
        });

    [Theory]
    [InlineData(6)] [InlineData(73)] [InlineData(54)] [InlineData(2044)]
    public void Definition_unit_precedes_negative_activation_value(int attribute)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = attribute is 54 or 2044 ? 2 : 1);
            f.Edit("typeDogma", f.Type, r => Attribute(r, attribute)["value"] = -1d);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Only_empty_modifier_arrays_are_legal(bool empty)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 6427, r => r["modifierInfo"] = empty ? new JsonArray()
                : new JsonArray(EffectFixture.Modifier(from: 309, target: 9)));
            if (empty)
            {
                var (_, plan, _) = RemoteSensorBoostComparisons.Compare(f);
                RemoteSensorBoostComparisons.NoTargetEdges(f, plan);
            }
            else Failure(f, "EVE_SENSOR_BOOST_METADATA", Metadata);
        });

    [Fact]
    public void Basic_skill_must_be_directly_named()
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => r["dogmaAttributes"]!.AsArray()
                .Single(a => a!["value"]!.GetValue<double>() == 3433)!["value"] = 3310d);
            Failure(f, "EVE_SENSOR_BOOST_METADATA", Metadata);
        });

    [Fact]
    public void Missing_training_preserves_global_priority_and_complete_diagnostics()
        => new RemoteSensorBoostFixture().Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("3433");
            f.Edit("dogmaEffects", 6427, r => r["distribution"] = 999);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            RemoteSensorBoostComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("EVE_SENSOR_BOOST_METADATA", Assert.Single(actual.Coverage,
                c => c.SourceId == "module.boost" && c.EffectId == 6427).Error!.Code);
        });

    [Fact]
    public void Active_state_failure_precedes_metadata_failure()
        => new RemoteSensorBoostFixture().Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 6427)!["isDefault"] = false);
            f.Edit("dogmaEffects", 6427, r => r["distribution"] = 999);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            RemoteSensorBoostComparisons.Coverage(reference.Analysis, actual);
        });

    [Fact]
    public void Changed_data_binding_has_no_plan_or_coverage()
        => new RemoteSensorBoostFixture().Check(f =>
        {
            f.Admit(); var changed = new RemoteSensorBoostFixture();
            changed.Edit("typeDogma", changed.Type, r => Attribute(r, 309)["value"] = 17d); changed.Admit();
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, changed.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("DATA_BINDING", actual.Error!.Code);
            Assert.Empty(actual.Coverage); Assert.Empty(actual.SemanticBindings);
        });

    internal static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static void AttributeFailure(RemoteSensorBoostFixture f, int attribute)
    {
        Failure(f, "EVE_SENSOR_BOOST_ATTRIBUTE", "Explicit sensor boost attribute required: module.boost/" + attribute);
        Assert.Equal("module.boost/" + attribute, f.Actual!.Error!.Declaration!.Path);
    }

    private static void Failure(RemoteSensorBoostFixture f, string code, string detail)
    {
        f.Admit(); var reference = f.Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        Assert.Null(actual.Plan); Assert.Equal(code, actual.Error!.Code);
        Assert.Equal(detail, actual.Error.Declaration!.Detail);
        RemoteSensorBoostComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.boost" && c.EffectId == 6427);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Equal(code, row.Error!.Code);
        Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
        Assert.Same(f.Data.Effects.Single(e => e.Record.Id == 6427).Record, row.EffectSource);
        Assert.NotEmpty(actual.Error.Declaration.Source!.Sources);
    }
}
