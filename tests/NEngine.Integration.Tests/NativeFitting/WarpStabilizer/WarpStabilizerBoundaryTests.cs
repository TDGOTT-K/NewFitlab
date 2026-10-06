using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpStabilizer;

public sealed class WarpStabilizerBoundaryTests
{
    [Theory]
    [InlineData("name")] [InlineData("effectCategoryID")]
    [InlineData("durationAttributeID")] [InlineData("dischargeAttributeID")]
    [InlineData("rangeChance")] [InlineData("electronicChance")] [InlineData("propulsionChance")]
    [InlineData("disallowAutoRepeat")] [InlineData("isAssistance")] [InlineData("isOffensive")]
    [InlineData("isWarpSafe")] [InlineData("rangeAttributeID")] [InlineData("falloffAttributeID")]
    [InlineData("default")] [InlineData("modifier-domain")] [InlineData("modifier-operation")]
    [InlineData("modifier-source")] [InlineData("modifier-target")] [InlineData("modifier-extra")]
    [InlineData("modifier-func")]
    public void Exact_metadata_and_target_rule_refusals_match_unmodified_public_coverage(string field)
    {
        var files = new StaticDataFixture();
        if (field == "default")
            PropulsionFixture.Mutate(files, "typeDogma", 10998, row =>
                row["dogmaEffects"]!.AsArray().Single(e => e!["effectID"]!.GetValue<int>() == 8121)!
                    ["isDefault"] = false);
        else
            PropulsionFixture.Mutate(files, "dogmaEffects", 8121, row =>
            {
                if (field == "name") row[field] = "changedStabilizer";
                else if (field.StartsWith("modifier-", StringComparison.Ordinal))
                {
                    var modifier = row["modifierInfo"]![0]!;
                    switch (field)
                    {
                        case "modifier-domain": modifier["domain"] = "itemID"; break;
                        case "modifier-operation": modifier["operation"] = 6; break;
                        case "modifier-source": modifier["modifyingAttributeID"] = 104; break;
                        case "modifier-target": modifier["modifiedAttributeID"] = 105; break;
                        case "modifier-func": modifier["func"] = "LocationModifier"; break;
                        default: modifier["extra"] = false; break;
                    }
                }
                else if (field.EndsWith("AttributeID", StringComparison.Ordinal)) row[field] = 105;
                else if (field == "effectCategoryID") row[field] = 0;
                else row[field] = true;
            });
        using var fixture = new WarpStabilizerFixture("metadata-" + field, files,
            WarpStabilizerFixture.Request(files, 10998, active: field != "modifier-func"));
        var expected = WarpStabilizerReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        var publicCoverage = Assert.Single(expected.Analysis.Coverage,
            c => c.SourceId == "module.stab" && c.EffectId == 8121);
        Assert.Equal("unsupported_static", publicCoverage.Status);
        Assert.Equal("EVE_STABILIZER_METADATA", publicCoverage.Reason);
        var actual = WarpStabilizerReference.Application(fixture, expected);
        var coverage = Assert.Single(actual.Coverage, c => c.SourceId == "module.stab" && c.EffectId == 8121);
        Assert.Equal(publicCoverage.Reason, coverage.Error!.Code); Assert.Null(actual.Plan);
        Assert.Equal("EVE_COMPILE_COVERAGE", Assert.IsType<EngineException>(expected.CompileFailure).Code);
        fixture.Complete();
    }

    [Theory]
    [InlineData(6, true)] [InlineData(73, true)] [InlineData(669, true)] [InlineData(105, true)]
    [InlineData(6, false)] [InlineData(73, false)] [InlineData(669, false)] [InlineData(105, false)]
    public void Each_source_attribute_requires_its_exact_unit_before_application(int attribute, bool active)
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaAttributes", attribute,
            row => row["unitID"] = attribute == 6 ? 101 : 114);
        using var fixture = new WarpStabilizerFixture($"unit-{attribute}-{active}", files,
            WarpStabilizerFixture.Request(files, 10998, active));
        var expected = WarpStabilizerReference.Run(fixture);
        WarpStabilizerReference.PublicExceptions(expected, "EVE_STABILIZER_ATTRIBUTE",
            "Sourced fitted attribute required.");
        var actual = WarpStabilizerReference.Native(fixture);
        Assert.Equal("EVE_STABILIZER_ATTRIBUTE", Assert.Single(actual.Coverage,
            c => c.EffectId == 8121).Error!.Code);
        Assert.Null(actual.Plan); fixture.Complete();
    }

    [Theory]
    [InlineData(6)] [InlineData(73)] [InlineData(669)] [InlineData(105)]
    public void Missing_explicit_source_preserves_the_public_gate_and_no_plan(int attribute)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 10998, attribute, null);
        using var fixture = new WarpStabilizerFixture("missing-" + attribute, files,
            WarpStabilizerFixture.Request(files, 10998));
        var expected = WarpStabilizerReference.Run(fixture);
        Assert.NotNull(expected.CompileFailure);
        if (expected.AnalyzeFailure is EngineException)
        {
            WarpStabilizerReference.PublicExceptions(expected, attribute == 105
                ? "STABILIZER_STRENGTH" : "EVE_STABILIZER_ATTRIBUTE", attribute == 105
                ? "Negative integral self stabilization required." : "Bounded duration, delay and cost required.");
            var native = WarpStabilizerReference.Native(fixture);
            // Frozen Validate rejects missing explicit sources before Project can throw a different code.
            Assert.Null(native.Plan); Assert.Equal("EVE_STABILIZER_ATTRIBUTE", native.Error!.Code);
            var row = Assert.Single(native.Coverage, c => c.EffectId == 8121);
            Assert.Equal("EVE_STABILIZER_ATTRIBUTE", row.Error!.Code);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, row.Error.Category);
            var declaration = row.Error.Declaration!;
            Assert.Equal(EveDeclarativeFailure.Source, declaration.Category);
            Assert.Equal(row.Error.Code, declaration.Code);
            Assert.Equal("module.stab/" + attribute, declaration.Path); Assert.Null(declaration.ModifierIndex);
            Assert.Equal("Explicit source attribute and unit required.", declaration.Detail);
            Assert.Same(fixture.Plan.Instances.Single(i => i.Id == "module.stab").TypeSource, declaration.Source);
            fixture.Complete(); return;
        }
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        var actual = WarpStabilizerReference.Application(fixture, expected);
        Assert.Null(actual.Plan); Assert.NotNull(actual.Error);
        var publicCoverage = Assert.Single(expected.Analysis.Coverage, c => c.EffectId == 8121);
        Assert.Equal("unsupported_static", publicCoverage.Status);
        Assert.Equal(publicCoverage.Reason, Assert.Single(actual.Coverage, c => c.EffectId == 8121).Error!.Code);
        fixture.Complete();
    }

    [Theory]
    [InlineData("group")] [InlineData("category")] [InlineData("required-skill")]
    public void Module_family_and_required_skill_gates_preserve_actual_early_refusal(string field)
    {
        var files = new StaticDataFixture(); var request = WarpStabilizerFixture.Request(files, 10998);
        if (field == "group") PropulsionFixture.Mutate(files, "types", 10998, row => row["groupID"] = 25);
        else if (field == "category") PropulsionFixture.Mutate(files, "groups", 315, row => row["categoryID"] = 6);
        else PropulsionFixture.Mutate(files, "typeDogma", 10998, row =>
        {
            var attributes = row["dogmaAttributes"]!.AsArray();
            for (var i = attributes.Count - 1; i >= 0; i--)
                if (attributes[i]!["attributeID"]!.GetValue<int>() is 182 or 277) attributes.RemoveAt(i);
        });
        using var fixture = new WarpStabilizerFixture("family-" + field, files, request);
        var expected = WarpStabilizerReference.Run(fixture);
        Assert.NotNull(expected.CompileFailure);
        if (fixture.Instances!.Plan is null)
        {
            Assert.NotNull(fixture.Instances.Error);
            if (expected.Analysis is { } analysis) Assert.NotEmpty(analysis.Errors);
            else Assert.IsType<EngineException>(expected.AnalyzeFailure);
            fixture.Complete(); return;
        }
        var actual = WarpStabilizerReference.Application(fixture, expected);
        Assert.Null(actual.Plan); Assert.NotNull(actual.Error); fixture.Complete();
    }

    [Theory]
    [InlineData(6, -1, "EVE_STABILIZER_ATTRIBUTE")]
    [InlineData(73, 0, "EVE_STABILIZER_ATTRIBUTE")]
    [InlineData(669, 0, "EVE_STABILIZER_ATTRIBUTE")]
    [InlineData(105, 0, "STABILIZER_STRENGTH")]
    [InlineData(105, -1.5, "STABILIZER_STRENGTH")]
    [InlineData(105, -1000000001, "STABILIZER_STRENGTH")]
    public void Source_value_gates_preserve_actual_public_error_priority(int attribute, double value, string code)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 10998, attribute, value);
        using var fixture = new WarpStabilizerFixture($"value-{attribute}-{value}", files,
            WarpStabilizerFixture.Request(files, 10998));
        var expected = WarpStabilizerReference.Run(fixture);
        WarpStabilizerReference.PublicExceptions(expected, code, attribute == 105
            ? "Negative integral self stabilization required." : "Bounded duration, delay and cost required.");
        var actual = WarpStabilizerReference.Native(fixture);
        Assert.Equal(code, Assert.Single(actual.Coverage, c => c.EffectId == 8121).Error!.Code);
        Assert.Null(actual.Plan); fixture.Complete();
    }

    [Fact]
    public void State_error_precedes_skill_and_adapter_refusal_without_downstream_plan()
    {
        var files = new StaticDataFixture(); var request = WarpStabilizerFixture.Request(files, 10998,
            overheated: true);
        request["skills"]!["3455"] = 0; PropulsionFixture.Value(files, 10998, 105, 0);
        using var fixture = new WarpStabilizerFixture("priority", files, request);
        var expected = WarpStabilizerReference.Run(fixture);
        WarpStabilizerReference.PublicExceptions(expected, "EVE_STABILIZER_INPUT",
            "Unscripted cold conventional stabilizer required.");
        var module = fixture.Plan.Instances.Single(i => i.Id == "module.stab");
        var discovery = EveModuleConfigurations.Describe(expected.Store, module.TypeId, module.GroupId);
        fixture.Save("public-state-discovery.json", discovery);
        var actual = WarpStabilizerReference.Native(fixture);
        Assert.Equal(EveOrdinaryEffectFailure.State, actual.Error!.Category); Assert.Null(actual.Plan);
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", actual.Error.Code);
        var state = Assert.Single(actual.StateDiagnostics);
        StateAssertions.Discovery(discovery, true, true, actual.StateDiagnostics);
        StateAssertions.Origins(fixture.Plan, actual.StateDiagnostics);
        Assert.Equal("Requested Overheated on a module with no declared overload effect.", state.Message);
        Assert.Equal("stab", state.InstanceId); Assert.Null(state.Details);
        Assert.Equal("EVE_STABILIZER_METADATA", Assert.Single(actual.Coverage,
            c => c.EffectId == 8121).Error!.Code);
        Assert.NotEmpty(actual.SkillDiagnostics); fixture.Complete();
    }
}
