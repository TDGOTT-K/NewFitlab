using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Disruption;

public sealed class DisruptionBoundaryTests
{
    [Theory]
    [InlineData("name")] [InlineData("effectCategoryID")] [InlineData("durationAttributeID")]
    [InlineData("dischargeAttributeID")] [InlineData("rangeAttributeID")] [InlineData("falloffAttributeID")]
    [InlineData("distribution")] [InlineData("resistanceAttributeID")]
    [InlineData("rangeChance")] [InlineData("electronicChance")] [InlineData("propulsionChance")]
    [InlineData("isAssistance")] [InlineData("isOffensive")] [InlineData("disallowAutoRepeat")]
    [InlineData("modifierInfo")] [InlineData("default")] [InlineData("direct-skill")] [InlineData("group")]
    public void Exact_source_metadata_rejects_even_inactive_before_channel_gate(string field)
    {
        var files = new StaticDataFixture(); var request = DisruptionFixture.Request(files, 2108, active: false);
        if (field == "default") PropulsionFixture.Mutate(files, "typeDogma", 2108, row =>
            row["dogmaEffects"]!.AsArray().Single(e => e!["effectID"]!.GetValue<int>() == 6424)!
                ["isDefault"] = false);
        else if (field == "direct-skill") PropulsionFixture.Mutate(files, "typeDogma", 2108, row =>
        {
            var attributes = row["dogmaAttributes"]!.AsArray();
            for (var i = attributes.Count - 1; i >= 0; i--)
                if (attributes[i]!["attributeID"]!.GetValue<int>() == 182) attributes.RemoveAt(i);
        });
        else if (field == "group") PropulsionFixture.Mutate(files, "types", 2108, row => row["groupID"] = 208);
        else PropulsionFixture.Mutate(files, "dogmaEffects", 6424, row => Change(row, field));
        PropulsionFixture.Mutate(files, "dogmaAttributes", 767, row => row["unitID"] = 113);
        using var fixture = new DisruptionFixture("metadata-" + field, files, request);
        Refusal(fixture, "EVE_DISRUPTION_METADATA", "Disruption metadata differs from admitted source rules.");
        fixture.Complete();
    }

    [Theory]
    [InlineData("name", "unit", "EVE_DISRUPTION_METADATA")]
    [InlineData("distribution", "missing", "EVE_DISRUPTION_METADATA")]
    [InlineData("resistanceAttributeID", "unit", "EVE_DISRUPTION_METADATA")]
    [InlineData("rangeChance", "unit", "EVE_DISRUPTION_ATTRIBUTE")]
    [InlineData("modifierInfo", "missing", "EVE_DISRUPTION_ATTRIBUTE")]
    [InlineData("rangeChance", "wrong-value", "EVE_DISRUPTION_METADATA")]
    public void Dampener_2138_metadata_middle_keeps_original_short_circuit_order(
        string field, string source, string code)
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaEffects", 6422, row => Change(row, field));
        if (source == "unit") PropulsionFixture.Mutate(files, "dogmaAttributes", 2138,
            row => row["unitID"] = 113);
        else PropulsionFixture.Value(files, 1968, 2138, source == "missing" ? null : 2113);
        using var fixture = new DisruptionFixture($"middle-{field}-{source}", files,
            DisruptionFixture.Request(files, 1968, active: false));
        Refusal(fixture, code, code == "EVE_DISRUPTION_ATTRIBUTE"
            ? "Explicit attribute with admitted unit required: module.disrupt/2138"
            : "Disruption metadata differs from admitted source rules.", code == "EVE_DISRUPTION_ATTRIBUTE"
            ? 2138 : null); fixture.Complete();
    }

    [Theory]
    [InlineData(1968, 309, true)] [InlineData(1968, 566, false)]
    [InlineData(2108, 767, true)] [InlineData(2108, 351, false)] [InlineData(2108, 349, false)]
    [InlineData(37543, 547, true)] [InlineData(37543, 596, true)]
    [InlineData(37543, 847, false)] [InlineData(37543, 848, false)]
    [InlineData(2108, 6, true)] [InlineData(2108, 73, false)]
    [InlineData(2108, 54, true)] [InlineData(2108, 2044, false)]
    public void Every_channel_and_activation_unit_requires_explicit_definition_and_value(
        int type, int attribute, bool active)
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaAttributes", attribute,
            row => row["unitID"] = attribute == 596 ? 105 : 113);
        PropulsionFixture.Value(files, type, attribute, null);
        using var fixture = new DisruptionFixture($"unit-{type}-{attribute}-{active}", files,
            DisruptionFixture.Request(files, type, active));
        Refusal(fixture, "EVE_DISRUPTION_ATTRIBUTE",
            "Explicit attribute with admitted unit required: module.disrupt/" + attribute, attribute);
        fixture.Complete();
    }

    [Theory]
    [InlineData(1968, 309)] [InlineData(1968, 2138)]
    [InlineData(2108, 767)] [InlineData(37543, 596)]
    [InlineData(2108, 6)] [InlineData(2108, 73)] [InlineData(2108, 54)] [InlineData(2108, 2044)]
    public void Missing_explicit_input_never_falls_back_to_a_declared_default(int type, int attribute)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, type, attribute, null);
        using var fixture = new DisruptionFixture($"missing-{type}-{attribute}", files,
            DisruptionFixture.Request(files, type, active: false));
        Refusal(fixture, "EVE_DISRUPTION_ATTRIBUTE",
            "Explicit attribute with admitted unit required: module.disrupt/" + attribute, attribute);
        fixture.Complete();
    }

    [Theory]
    [InlineData(6, -1)] [InlineData(73, 0)] [InlineData(54, -1)] [InlineData(2044, -1)]
    public void Original_Validate_activation_value_constraints_keep_their_exact_error(int attribute, double value)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 2108, attribute, value);
        using var fixture = new DisruptionFixture("value-" + attribute, files,
            DisruptionFixture.Request(files, 2108, active: false));
        Refusal(fixture, "EVE_DISRUPTION_VALUE", "Invalid activation or range input.", attribute);
        fixture.Complete();
    }

    [Theory]
    [InlineData(767, 351)] [InlineData(351, 349)] [InlineData(349, 6)]
    [InlineData(6, 73)] [InlineData(73, 54)] [InlineData(54, 2044)]
    public void Original_order_keeps_earlier_read_or_value_fault_before_later_definition(int first, int later)
    {
        var files = new StaticDataFixture();
        if (first is 767 or 351 or 349) PropulsionFixture.Value(files, 2108, first, null);
        else PropulsionFixture.Value(files, 2108, first, first == 73 ? 0 : -1);
        PropulsionFixture.Mutate(files, "dogmaAttributes", later, row => row["unitID"] = 113);
        using var fixture = new DisruptionFixture($"order-{first}-{later}", files,
            DisruptionFixture.Request(files, 2108, active: false));
        var explicitRead = first is 767 or 351 or 349;
        Refusal(fixture, explicitRead ? "EVE_DISRUPTION_ATTRIBUTE" : "EVE_DISRUPTION_VALUE", explicitRead
            ? "Explicit attribute with admitted unit required: module.disrupt/" + first
            : "Invalid activation or range input.", first); fixture.Complete();
    }

    [Fact]
    public void Prestate_refusal_keeps_priority_over_skill_and_source_validation()
    {
        var files = new StaticDataFixture(); var request = DisruptionFixture.Request(files, 2108,
            active: false, overheated: true);
        request["skills"]!["3434"] = 0; PropulsionFixture.Value(files, 2108, 73, 0);
        PropulsionFixture.Mutate(files, "typeDogma", 2108, row =>
        {
            var effects = row["dogmaEffects"]!.AsArray();
            for (var i = effects.Count - 1; i >= 0; i--)
                if (effects[i]!["effectID"]!.GetValue<int>() is not (6424 or 13)) effects.RemoveAt(i);
        });
        using var fixture = new DisruptionFixture("state-skill-source", files, request);
        var expected = DisruptionReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", expected.Analysis.Errors[0].Code);
        Assert.Equal("EVE_COMPILE_COVERAGE", Assert.IsType<EngineException>(expected.CompileFailure).Code);
        var actual = DisruptionReference.Native(fixture); Assert.Null(actual.Plan);
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", actual.Error!.Code);
        Assert.NotEmpty(actual.SkillDiagnostics); var state = Assert.Single(actual.StateDiagnostics);
        Assert.Equal("disrupt", state.InstanceId); Assert.Null(state.Details);
        Assert.Equal("Requested Overheated on a module with no declared overload effect.", state.Message);
        StateAssertions.Origins(fixture.Plan, actual.StateDiagnostics);
        var module = fixture.Plan.Instances.Single(i => i.Id == "module.disrupt");
        StateAssertions.Discovery(EveModuleConfigurations.Describe(expected.Store, module.TypeId, module.GroupId),
            false, true, actual.StateDiagnostics);
        Assert.Equal("EVE_DISRUPTION_VALUE", Assert.Single(actual.Coverage, c => c.EffectId == 6424).Error!.Code);
        fixture.Complete();
    }

    private static void Change(JsonObject row, string field)
    {
        if (field == "name") row[field] = "differentDisruption";
        else if (field.EndsWith("ID", StringComparison.Ordinal) || field == "distribution") row[field] = 105;
        else if (field == "isOffensive") row[field] = false;
        else if (field == "modifierInfo") row[field] = new JsonArray(new JsonObject
        {
            ["domain"] = "itemID", ["func"] = "ItemModifier", ["modifyingAttributeID"] = 767,
            ["modifiedAttributeID"] = 767, ["operation"] = 2
        });
        else row[field] = true;
    }

    private static void Refusal(DisruptionFixture fixture, string code, string detail, int? attribute = null)
    {
        var expected = DisruptionReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        var effect = DisruptionTests.Effect(fixture.Plan.Instances.Single(i => i.Id == "module.disrupt").TypeId);
        var publicRow = Assert.Single(expected.Analysis.Coverage,
            c => c.SourceId == "module.disrupt" && c.EffectId == effect);
        Assert.Equal("unsupported_static", publicRow.Status); Assert.Equal(code, publicRow.Reason);
        Assert.Equal("EVE_COMPILE_COVERAGE", Assert.IsType<EngineException>(expected.CompileFailure).Code);
        var native = DisruptionReference.Application(fixture, expected); Assert.Null(native.Plan);
        var row = Assert.Single(native.Coverage, c => c.SourceId == "module.disrupt" && c.EffectId == effect);
        Assert.Equal(code, row.Error!.Code); Assert.Equal(EveOrdinaryEffectFailure.Declaration, row.Error.Category);
        var declaration = row.Error.Declaration!; Assert.Equal(code, declaration.Code);
        Assert.Equal(detail, declaration.Detail); Assert.Null(declaration.ModifierIndex);
        Assert.Equal(attribute is null ? $"effects[{effect}]" : $"module.disrupt/{attribute}", declaration.Path);
        Assert.Equal(attribute is null ? EveDeclarativeFailure.Effect : EveDeclarativeFailure.Source,
            declaration.Category); Assert.NotNull(declaration.Source);
    }
}
