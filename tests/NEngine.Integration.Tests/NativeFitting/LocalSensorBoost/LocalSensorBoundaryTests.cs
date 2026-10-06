using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.LocalSensorBoost;

public sealed class LocalSensorBoundaryTests
{
    [Theory]
    [InlineData("name")] [InlineData("durationAttributeID")] [InlineData("dischargeAttributeID")]
    [InlineData("rangeChance")] [InlineData("electronicChance")] [InlineData("propulsionChance")]
    [InlineData("disallowAutoRepeat")] [InlineData("isOffensive")] [InlineData("isAssistance")]
    [InlineData("rangeAttributeID")] [InlineData("falloffAttributeID")] [InlineData("resistanceAttributeID")]
    public void Metadata_is_validated_before_inactive_gate(string field)
        => new LocalSensorFixture(active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 2670, r =>
            {
                if (field == "name") r[field] = "wrong-sensor-name";
                else if (field.EndsWith("AttributeID", StringComparison.Ordinal)) r[field] = 999;
                else r[field] = true;
            });
            Failure(f, "EVE_LOCAL_SENSOR_METADATA", "Local sensor activation metadata differs from admitted rules.");
        });

    [Theory]
    [InlineData(566)] [InlineData(309)] [InlineData(1027)] [InlineData(1029)]
    [InlineData(1030)] [InlineData(1028)] [InlineData(6)] [InlineData(73)]
    public void Every_source_unit_is_validated_even_when_inactive(int attribute)
        => new LocalSensorFixture(active: false).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = 1);
            Failure(f, "EVE_LOCAL_SENSOR_ATTRIBUTE", "Explicit sensor strength and activation inputs required.");
            var declaration = Assert.IsType<EveDeclarativeEffectError>(f.Actual!.Error!.Declaration);
            Assert.Equal("module.sensor/" + attribute, declaration.Path);
            Assert.Equal(attribute, declaration.Source!.Id);
        });

    [Theory]
    [InlineData(566)] [InlineData(309)] [InlineData(1027)] [InlineData(1029)]
    [InlineData(1030)] [InlineData(1028)] [InlineData(6)] [InlineData(73)]
    public void Every_source_negative_value_is_rejected_before_inactive(int attribute)
        => new LocalSensorFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", 1973, r => Attribute(r, attribute)["value"] = -1d);
            Failure(f, "EVE_LOCAL_SENSOR_ATTRIBUTE", "Explicit sensor strength and activation inputs required.");
            Assert.Equal("module.sensor/" + attribute, f.Actual!.Error!.Declaration!.Path);
        });

    [Fact]
    public void Zero_duration_is_rejected()
        => new LocalSensorFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", 1973, r => Attribute(r, 73)["value"] = 0d);
            Failure(f, "EVE_LOCAL_SENSOR_ATTRIBUTE", "Explicit sensor strength and activation inputs required.");
            Assert.Equal("module.sensor/73", f.Actual!.Error!.Declaration!.Path);
        });

    [Fact]
    public void Attribute_order_precedes_modifier_error()
        => new LocalSensorFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", 1973, r =>
            {
                Attribute(r, 566)["value"] = -1d; Attribute(r, 309)["value"] = -2d;
            });
            f.Edit("dogmaEffects", 2670, r => r["modifierInfo"] = new JsonArray());
            Failure(f, "EVE_LOCAL_SENSOR_ATTRIBUTE", "Explicit sensor strength and activation inputs required.");
            Assert.Equal("module.sensor/566", f.Actual!.Error!.Declaration!.Path);
        });

    [Theory]
    [InlineData("count")] [InlineData("domain")] [InlineData("func")]
    [InlineData("operation")] [InlineData("modifyingAttributeID")] [InlineData("modifiedAttributeID")]
    public void Exact_six_ordered_modifier_mapping_is_required(string field)
        => new LocalSensorFixture(active: false).Check(f =>
        {
            f.Edit("dogmaEffects", 2670, r =>
            {
                if (field == "count") r["modifierInfo"]!.AsArray().RemoveAt(5);
                else if (field is "domain" or "func") r["modifierInfo"]![0]![field] = "wrong";
                else r["modifierInfo"]![0]![field] = 999;
            });
            Failure(f, "EVE_LOCAL_SENSOR_METADATA", field == "count"
                ? "Exactly six local sensor modifiers required." : "Local sensor modifier mapping differs.");
        });

    [Theory]
    [InlineData(29009, false)] [InlineData(29011, false)] [InlineData(41155, false)]
    [InlineData(29009, true)] [InlineData(29011, true)] [InlineData(41155, true)]
    public void Script_loaded_sensor_retains_existing_charge_capability_barrier(int script, bool explain)
        => new LocalSensorFixture(script: script).Check(f =>
        {
            f.Admit(); var service = new EveNativeStaticService(f.Data);
            EveOrdinaryChargeResult charge;
            if (explain)
            {
                var result = service.ExplainOrdinaryInitialEvaluation(f.Input, [new("ship", 76, true)]);
                Assert.Equal(EveNativeStaticState.ChargeRejected, result.State); charge = result.ChargeValidation!;
                Assert.Null(result.Application); Assert.Null(result.GraphAdmission); Assert.Null(result.Explanation);
                Assert.Null(result.Qualification);
            }
            else
            {
                var result = service.EvaluateOrdinary(f.Input, [new("ship", 76, true)]);
                Assert.Equal(EveNativeStaticState.ChargeRejected, result.State); charge = result.ChargeValidation!;
                Assert.Null(result.Application); Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation);
                Assert.Null(result.Qualification);
            }
            Assert.Equal("ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", charge.Failure!.Code);
            Assert.NotEqual(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        });

    [Fact]
    public void Missing_skill_has_priority_over_sensor_validation_and_keeps_full_diagnostics()
        => new LocalSensorFixture(active: false).Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("3428");
            f.Edit("dogmaEffects", 2670, r => r["name"] = "wrong");
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            LocalSensorComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            Assert.Equal("EVE_LOCAL_SENSOR_METADATA", Assert.Single(actual.Coverage, c => c.EffectId == 2670)
                .Error!.Code);
        });

    [Fact]
    public void Trusted_sensor_edges_reject_other_instanceplan_even_for_equal_input()
        => new LocalSensorFixture().Check(f =>
        {
            f.Admit(); var second = EveFitInstanceAdmission.Compile(f.Input, f.Data); Assert.Null(second.Error);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); var sensor = LocalSensorComparisons.SensorEdges(actual.Plan!);
            var rejected = EveNativeGraphAdmission.CompileExpanded(second.Plan!, f.Data, [sensor], []);
            Assert.Null(rejected.Query); Assert.Equal(EveNativeGraphFailure.DataBinding, rejected.Error!.Category);
            Assert.NotSame(f.Plan, second.Plan);
        });

    [Fact]
    public void Changed_data_binding_never_returns_coverage_or_partial_plan()
        => new LocalSensorFixture().Check(f =>
        {
            f.Admit(); var changed = new LocalSensorFixture();
            changed.Edit("typeDogma", 1973, r => Attribute(r, 566)["value"] = 26d); changed.Admit();
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, changed.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("DATA_BINDING", actual.Error!.Code); Assert.Empty(actual.Coverage);
        });

    private static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static void Failure(LocalSensorFixture f, string code, string message)
    {
        f.Admit(); var reference = f.Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        Assert.Null(actual.Plan); Assert.Equal(code, actual.Error!.Code);
        Assert.Equal(message, actual.Error.Declaration!.Detail);
        LocalSensorComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.EffectId == 2670);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Equal(code, row.Error!.Code);
        Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
        Assert.NotEmpty(actual.Error.Declaration!.Source!.Sources);
    }
}
