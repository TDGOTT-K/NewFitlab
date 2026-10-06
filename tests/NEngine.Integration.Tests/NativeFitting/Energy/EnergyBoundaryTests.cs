using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Energy;

public sealed class EnergyBoundaryTests
{
    [Theory]
    [InlineData("name")] [InlineData("effectCategoryID")] [InlineData("durationAttributeID")]
    [InlineData("dischargeAttributeID")] [InlineData("rangeAttributeID")] [InlineData("falloffAttributeID")]
    [InlineData("resistanceAttributeID")] [InlineData("isAssistance")] [InlineData("isOffensive")]
    [InlineData("rangeChance")] [InlineData("electronicChance")] [InlineData("propulsionChance")]
    [InlineData("disallowAutoRepeat")] [InlineData("modifierInfo")] [InlineData("fittingUsageChanceAttributeID")]
    [InlineData("default")] [InlineData("direct-skill")] [InlineData("group")]
    public void Exact_metadata_rejects_before_inactive_and_attribute_errors(string field)
    {
        var files = new StaticDataFixture(); var request = EnergyFixture.Request(files, 533, active: false);
        if (field == "default")
            PropulsionFixture.Mutate(files, "typeDogma", 533, row => row["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 6187)!["isDefault"] = false);
        else if (field == "direct-skill")
            PropulsionFixture.Mutate(files, "typeDogma", 533, row =>
            {
                var attributes = row["dogmaAttributes"]!.AsArray();
                for (var i = attributes.Count - 1; i >= 0; i--)
                    if (attributes[i]!["attributeID"]!.GetValue<int>() == 182) attributes.RemoveAt(i);
            });
        else if (field == "group") PropulsionFixture.Mutate(files, "types", 533, row => row["groupID"] = 67);
        else PropulsionFixture.Mutate(files, "dogmaEffects", 6187, row =>
        {
            if (field == "name") row[field] = "differentEnergy";
            else if (field.EndsWith("ID", StringComparison.Ordinal)) row[field] = 105;
            else if (field == "modifierInfo") row[field] = new JsonArray(new JsonObject
            {
                ["domain"] = "itemID", ["func"] = "ItemModifier", ["modifyingAttributeID"] = 97,
                ["modifiedAttributeID"] = 97, ["operation"] = 2
            });
            else if (field == "isOffensive") row[field] = false;
            else row[field] = true;
        });
        // Metadata must win over a later bad source value, even in the inactive state.
        PropulsionFixture.Value(files, 533, 97, 0);
        using var fixture = new EnergyFixture("metadata-" + field, files, request);
        Refusal(fixture, "EVE_ENERGY_METADATA", "Energy effect differs from the admitted source binding.");
        fixture.Complete();
    }

    [Theory]
    [InlineData(97, true)] [InlineData(73, true)] [InlineData(6, true)]
    [InlineData(54, true)] [InlineData(2044, true)]
    [InlineData(97, false)] [InlineData(73, false)] [InlineData(6, false)]
    [InlineData(54, false)] [InlineData(2044, false)]
    [InlineData(90, true)] [InlineData(90, false)]
    public void Ordered_definition_before_value_units_reject_active_and_inactive(int attribute, bool active)
    {
        var type = attribute == 90 ? 530 : 533; var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaAttributes", attribute, row => row["unitID"] = 113);
        PropulsionFixture.Value(files, type, attribute, 0);
        using var fixture = new EnergyFixture($"unit-{attribute}-{active}", files,
            EnergyFixture.Request(files, type, active));
        Refusal(fixture, "EVE_ENERGY_ATTRIBUTE", "Invalid energy attribute unit.", attribute);
        fixture.Complete();
    }

    [Theory]
    [InlineData(97, 0)] [InlineData(73, 0)] [InlineData(6, -1)]
    [InlineData(54, -1)] [InlineData(2044, -1)]
    public void Invalid_values_preserve_original_error_path_and_no_plan(int attribute, double value)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 533, attribute, value);
        using var fixture = new EnergyFixture("value-" + attribute, files, EnergyFixture.Request(files, 533));
        Refusal(fixture, "EVE_ENERGY_ATTRIBUTE", "Missing or invalid energy input: module.energy/" + attribute,
            attribute); fixture.Complete();
    }

    [Theory]
    [InlineData(97)] [InlineData(73)] [InlineData(6)] [InlineData(54)]
    public void Other_defaults_do_not_replace_missing_explicit_inputs(int attribute)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 533, attribute, null);
        using var fixture = new EnergyFixture("missing-" + attribute, files,
            EnergyFixture.Request(files, 533, active: false));
        Refusal(fixture, "EVE_ENERGY_ATTRIBUTE", "Missing or invalid energy input: module.energy/" + attribute,
            attribute); fixture.Complete();
    }

    [Fact]
    public void Nonzero_falloff_default_is_not_the_official_missing_input_exception()
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 529, 2044, null);
        PropulsionFixture.Mutate(files, "dogmaAttributes", 2044, row => row["defaultValue"] = 1);
        using var fixture = new EnergyFixture("nonzero-default", files, EnergyFixture.Request(files, 529));
        Refusal(fixture, "EVE_ENERGY_ATTRIBUTE", "Missing or invalid energy input: module.energy/2044", 2044);
        fixture.Complete();
    }

    [Theory]
    [InlineData(529, "value")] [InlineData(529, "missing")] [InlineData(529, "unit")]
    [InlineData(530, "value")] [InlineData(530, "missing")] [InlineData(530, "unit")]
    [InlineData(529, "target")] [InlineData(533, "target")]
    public void Resistance_reference_and_target_definition_keep_their_distinct_gate(int type, string field)
    {
        var files = new StaticDataFixture(); var target = type == 529 ? 2116 : 2045;
        if (field == "value") PropulsionFixture.Value(files, type, 2138, target == 2116 ? 2045 : 2116);
        else if (field == "missing") PropulsionFixture.Value(files, type, 2138, null);
        else PropulsionFixture.Mutate(files, "dogmaAttributes", field == "target" ? target : 2138,
            row => row["unitID"] = 113);
        using var fixture = new EnergyFixture($"resistance-{type}-{field}", files,
            EnergyFixture.Request(files, type, active: false));
        Refusal(fixture, "EVE_ENERGY_RESISTANCE", field == "target"
            ? "Invalid target resistance definition." : "Energy module must name its admitted target resistance.",
            field == "target" ? target : 2138); fixture.Complete();
    }

    [Theory]
    [InlineData(97, 73)] [InlineData(73, 6)] [InlineData(6, 54)] [InlineData(54, 2044)]
    public void Earlier_value_error_precedes_later_definition_error(int earlier, int later)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 533, earlier, earlier == 97 ? 0 : -1);
        PropulsionFixture.Mutate(files, "dogmaAttributes", later, row => row["unitID"] = 113);
        using var fixture = new EnergyFixture($"order-{earlier}-{later}", files,
            EnergyFixture.Request(files, 533, active: false));
        Refusal(fixture, "EVE_ENERGY_ATTRIBUTE", "Missing or invalid energy input: module.energy/" + earlier,
            earlier); fixture.Complete();
    }

    [Fact]
    public void State_then_skill_errors_remain_ahead_of_energy_source_refusal()
    {
        var files = new StaticDataFixture(); var request = EnergyFixture.Request(files, 533, overheated: true);
        request["items"]![0]!["active"] = false;
        request["skills"]!["3423"] = 0;
        PropulsionFixture.Mutate(files, "typeDogma", 533, row =>
        {
            var effects = row["dogmaEffects"]!.AsArray();
            for (var i = effects.Count - 1; i >= 0; i--)
                if (effects[i]!["effectID"]!.GetValue<int>() != 6187
                    && effects[i]!["effectID"]!.GetValue<int>() != 12) effects.RemoveAt(i);
        });
        PropulsionFixture.Value(files, 533, 97, 0);
        using var fixture = new EnergyFixture("state-skill-source", files, request);
        var expected = EnergyReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", expected.Analysis.Errors[0].Code);
        Assert.Equal("EVE_COMPILE_COVERAGE", Assert.IsType<EngineException>(expected.CompileFailure).Code);
        var native = EnergyReference.Native(fixture); Assert.Null(native.Plan);
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", native.Error!.Code);
        Assert.NotEmpty(native.SkillDiagnostics);
        var state = Assert.Single(native.StateDiagnostics); Assert.Equal("energy", state.InstanceId);
        Assert.Equal("Requested Overheated on a module with no declared overload effect.", state.Message);
        Assert.Null(state.Details); StateAssertions.Origins(fixture.Plan, native.StateDiagnostics);
        var module = fixture.Plan.Instances.Single(i => i.Id == "module.energy");
        StateAssertions.Discovery(EveModuleConfigurations.Describe(expected.Store, module.TypeId, module.GroupId),
            false, true, native.StateDiagnostics);
        Assert.Equal("EVE_ENERGY_ATTRIBUTE", Assert.Single(native.Coverage, c => c.EffectId == 6187).Error!.Code);
        fixture.Complete();
    }

    private static void Refusal(EnergyFixture fixture, string code, string detail, int? attribute = null)
    {
        var expected = EnergyReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        var effect = EnergyTests.Effect(fixture.Plan.Instances.Single(i => i.Id == "module.energy").TypeId);
        var publicRow = Assert.Single(expected.Analysis.Coverage,
            c => c.SourceId == "module.energy" && c.EffectId == effect);
        Assert.Equal("unsupported_static", publicRow.Status); Assert.Equal(code, publicRow.Reason);
        var compile = Assert.IsType<EngineException>(expected.CompileFailure);
        Assert.Equal("EVE_COMPILE_COVERAGE", compile.Code);
        var actual = EnergyReference.Application(fixture, expected); Assert.Null(actual.Plan);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.energy" && c.EffectId == effect);
        Assert.Equal(code, row.Error!.Code); Assert.Equal(EveOrdinaryEffectFailure.Declaration, row.Error.Category);
        var declaration = row.Error.Declaration!; Assert.Equal(code, declaration.Code);
        Assert.Equal(detail, declaration.Detail); Assert.Null(declaration.ModifierIndex);
        Assert.Equal(attribute is null ? $"effects[{effect}]" : $"module.energy/{attribute}", declaration.Path);
        Assert.Equal(attribute is null ? EveDeclarativeFailure.Effect : EveDeclarativeFailure.Source,
            declaration.Category); Assert.NotNull(declaration.Source);
    }
}
