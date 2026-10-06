using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

public sealed class WarpSourceBoundaryTests
{
    private const string Metadata =
        "Warp disruption activation or complete target modifier set differs from admitted metadata.";
    private const string Positive =
        "Positive duration/scrambler strength and nonnegative disruptor strength/cost/range required.";
    private const string Integral =
        "Explicit bounded integral strength required; only disruptor source strength may be zero.";

    [Fact]
    public void Paired_returned_analysis_metadata_refusals_preserve_independent_case_identity()
    {
        static WarpSourceFixture Create(bool active)
        {
            var files = new StaticDataFixture();
            PropulsionFixture.Mutate(files, "dogmaEffects", 5934, row => row["name"] = "differentWarpSource");
            PropulsionFixture.Value(files, 447, 1350, 0);
            return new WarpSourceFixture("paired-metadata-name-" + active, files,
                WarpSourceFixture.Request(files, 447, active: active));
        }
        using var first = Create(false);
        using var second = Create(true);
        Assert.NotSame(first.Data, second.Data); Assert.NotSame(first.Plan, second.Plan);
        Assert.NotSame(first.Data.Records, second.Data.Records);
        Assert.Equal(first.Data.Binding, second.Data.Binding);
        Assert.Equal(first.Data.SubsetSha256, second.Data.SubsetSha256);
        Assert.NotEqual(first.Plan.InputSha256, second.Plan.InputSha256);
        Refusal(first, "EVE_WARP_METADATA", Metadata, "effects[5934]");
        Refusal(second, "EVE_WARP_METADATA", Metadata, "effects[5934]");
        first.Complete(); second.Complete();
    }

    [Theory]
    [InlineData("name")] [InlineData("effectCategoryID")] [InlineData("durationAttributeID")]
    [InlineData("dischargeAttributeID")] [InlineData("rangeAttributeID")] [InlineData("distribution")]
    [InlineData("rangeChance")] [InlineData("electronicChance")] [InlineData("propulsionChance")]
    [InlineData("disallowAutoRepeat")] [InlineData("isAssistance")] [InlineData("isWarpSafe")]
    [InlineData("isOffensive")] [InlineData("falloffAttributeID")]
    [InlineData("resistanceAttributeID")] [InlineData("fittingUsageChanceAttributeID")]
    [InlineData("default")] [InlineData("group")] [InlineData("direct-skill")]
    public void Complete_metadata_refuses_inactive_before_invalid_explicit_source(string field)
    {
        var files = new StaticDataFixture();
        if (field == "default") PropulsionFixture.Mutate(files, "typeDogma", 447, row =>
            row["dogmaEffects"]!.AsArray().Single(e => e!["effectID"]!.GetValue<int>() == 5934)!
                ["isDefault"] = false);
        else if (field == "group") PropulsionFixture.Mutate(files, "types", 447, row => row["groupID"] = 208);
        else if (field == "direct-skill") RemoveSkills(files, 447);
        else PropulsionFixture.Mutate(files, "dogmaEffects", 5934, row =>
        {
            if (field == "name") row[field] = "differentWarpSource";
            else if (field.EndsWith("ID", StringComparison.Ordinal) || field == "distribution") row[field] = 105;
            else row[field] = field != "isOffensive";
        });
        PropulsionFixture.Value(files, 447, 1350, 0);
        using var fixture = new WarpSourceFixture("metadata-" + field, files,
            WarpSourceFixture.Request(files, 447, active: false));
        Refusal(fixture, "EVE_WARP_METADATA", Metadata, "effects[5934]");
        fixture.Complete();
    }

    [Theory]
    [InlineData(3242, 0, "domain")] [InlineData(3242, 0, "func")]
    [InlineData(3242, 0, "modifyingAttributeID")] [InlineData(3242, 0, "modifiedAttributeID")]
    [InlineData(3242, 0, "operation")] [InlineData(3242, 0, "extra")]
    [InlineData(447, 0, "domain")] [InlineData(447, 1, "skillTypeID")]
    [InlineData(447, 1, "func")] [InlineData(447, 2, "operation")]
    [InlineData(447, 3, "domain")] [InlineData(447, 3, "effectID")]
    [InlineData(447, 4, "func")] [InlineData(447, 4, "extra")]
    [InlineData(447, 4, "missing")] [InlineData(447, 3, "order")]
    public void Entire_one_or_five_modifier_objects_and_order_are_metadata(int type, int index, string field)
    {
        var files = new StaticDataFixture(); var effect = WarpSourceTests.Effect(type);
        PropulsionFixture.Mutate(files, "dogmaEffects", effect, row =>
        {
            var rules = row["modifierInfo"]!.AsArray();
            if (field == "missing") rules.RemoveAt(index);
            else if (field == "order")
            {
                var first = rules[index]!.DeepClone(); rules[index] = rules[index + 1]!.DeepClone();
                rules[index + 1] = first;
            }
            else if (field == "domain") rules[index]![field] = "shipID";
            else if (field == "func") rules[index]![field] = index >= 3 ? "EffectStarter"
                : index == 0 ? "LocationModifier" : "ItemModifier";
            else if (field == "extra") rules[index]![field] = true;
            else rules[index]![field] = field switch
            {
                "effectID" => 6442, "skillTypeID" => 3435, "operation" => index == 2 ? 2 : 7,
                "modifyingAttributeID" => 6, _ => 105
            };
        });
        using var fixture = new WarpSourceFixture($"rule-{type}-{index}-{field}", files,
            WarpSourceFixture.Request(files, type, active: false));
        Refusal(fixture, "EVE_WARP_METADATA", Metadata, $"effects[{effect}]"); fixture.Complete();
    }

    [Theory]
    [InlineData(6441, "name")] [InlineData(6441, "effectCategoryID")]
    [InlineData(6441, "durationAttributeID")] [InlineData(6441, "rangeAttributeID")]
    [InlineData(6442, "name")] [InlineData(6442, "effectCategoryID")]
    [InlineData(6442, "durationAttributeID")] [InlineData(6442, "rangeAttributeID")]
    public void Existing_stop_effect_metadata_rejects_before_source_reads(int stopped, string field)
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaEffects", stopped, row =>
        {
            if (field == "name") row[field] = "ordinaryPropulsion";
            else row[field] = field == "effectCategoryID" ? 2 : 73;
        });
        PropulsionFixture.Value(files, 447, 1350, 0);
        using var fixture = new WarpSourceFixture($"stop-{stopped}-{field}", files,
            WarpSourceFixture.Request(files, 447, active: false));
        Refusal(fixture, "EVE_WARP_STOP_EFFECT",
            "Referenced fighter propulsion effect identity or timing metadata differs.", $"effects[{stopped}]");
        fixture.Complete();
    }

    [Theory]
    [InlineData(6)] [InlineData(73)] [InlineData(54)] [InlineData(105)]
    [InlineData(1350)] [InlineData(1470)]
    public void Exact_explicit_units_are_checked_before_inactive_and_value(int attribute)
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaAttributes", attribute, row => row["unitID"] = 113);
        using var fixture = new WarpSourceFixture("unit-" + attribute, files,
            WarpSourceFixture.Request(files, 447, active: false));
        Refusal(fixture, "EVE_WARP_ATTRIBUTE",
            "Explicit source attribute with admitted unit required: module.tackle/" + attribute,
            "module.tackle/" + attribute);
        fixture.Complete();
    }

    [Theory]
    [InlineData(6)] [InlineData(54)] [InlineData(73)] [InlineData(105)]
    [InlineData(1350)] [InlineData(1470)]
    public void Missing_explicit_sources_never_use_real_declared_defaults_for_Validate(int attribute)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 447, attribute, null);
        using var fixture = new WarpSourceFixture("missing-" + attribute, files,
            WarpSourceFixture.Request(files, 447, active: false));
        Refusal(fixture, "EVE_WARP_ATTRIBUTE",
            "Explicit source attribute with admitted unit required: module.tackle/" + attribute,
            "module.tackle/" + attribute); fixture.Complete();
    }

    [Theory]
    [InlineData(6, -1)] [InlineData(73, 0)] [InlineData(54, -1)] [InlineData(105, -1)]
    public void Original_negative_and_zero_activation_gate_keeps_exact_layered_errors(int attribute, double value)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 447, attribute, value);
        using var fixture = new WarpSourceFixture("value-" + attribute, files,
            WarpSourceFixture.Request(files, 447, active: false));
        Refusal(fixture, "EVE_WARP_VALUE", Positive, "module.tackle/" + attribute); fixture.Complete();
    }

    [Theory]
    [InlineData(6, 73)] [InlineData(73, 54)] [InlineData(54, 105)]
    [InlineData(105, 1350)] [InlineData(1350, 1470)]
    public void Earlier_source_failure_wins_native_order_without_rewriting_public_Project_order(int first, int later)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 447, first, null);
        PropulsionFixture.Mutate(files, "dogmaAttributes", later, row => row["unitID"] = 113);
        using var fixture = new WarpSourceFixture($"order-{first}-{later}", files,
            WarpSourceFixture.Request(files, 447, active: false));
        Refusal(fixture, "EVE_WARP_ATTRIBUTE",
            "Explicit source attribute with admitted unit required: module.tackle/" + first,
            "module.tackle/" + first); fixture.Complete();
    }

    [Theory]
    [InlineData(105, 0, "EVE_WARP_VALUE")] [InlineData(105, 2.5, "EVE_WARP_STRENGTH")]
    [InlineData(105, 1000000001, "EVE_WARP_STRENGTH")]
    [InlineData(1350, 0, "EVE_WARP_STRENGTH")] [InlineData(1350, 1.5, "EVE_WARP_STRENGTH")]
    [InlineData(1350, 1000000001, "EVE_WARP_STRENGTH")]
    public void Raw_integral_strength_gate_is_preserved_separately_from_Project(
        int attribute, double value, string code)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 447, attribute, value);
        using var fixture = new WarpSourceFixture($"whole-{attribute}-{value}", files,
            WarpSourceFixture.Request(files, 447, active: false));
        Refusal(fixture, code, code == "EVE_WARP_VALUE" ? Positive : Integral, "module.tackle/" + attribute);
        fixture.Complete();
    }

    [Theory]
    [InlineData(true, "EVE_WARP_ATTRIBUTE")] [InlineData(false, "EVE_WARP_METADATA")]
    public void Civilian_zero_skill_Explicit105_short_circuit_precedes_metadata(bool missing, string code)
    {
        var files = new StaticDataFixture(); RemoveSkills(files, 3242);
        PropulsionFixture.Value(files, 3242, 105, missing ? null : 1);
        PropulsionFixture.Mutate(files, "dogmaEffects", 39, row => row["name"] = "differentCivilianSource");
        using var fixture = new WarpSourceFixture("civilian-" + missing, files,
            WarpSourceFixture.Request(files, 3242, active: false));
        Refusal(fixture, code, missing
            ? "Explicit source attribute with admitted unit required: module.tackle/105" : Metadata,
            missing ? "module.tackle/105" : "effects[39]"); fixture.Complete();
    }

    [Fact]
    public void Legal_civilian_zero_never_invents_a_direct_skill_requirement()
    {
        var files = new StaticDataFixture(); RemoveSkills(files, 3242);
        PropulsionFixture.Value(files, 3242, 105, 0);
        using var fixture = new WarpSourceFixture("civilian-zero", files, WarpSourceFixture.Request(files, 3242));
        Assert.Empty(fixture.Plan.Instances.Single(i => i.Id == "module.tackle").RequiredSkills);
        var expected = WarpSourceReference.Run(fixture); Assert.Null(expected.CompileFailure);
        WarpSourceTests.Success(fixture, WarpSourceReference.Application(fixture, expected), 3242);
        fixture.Complete();
    }

    [Fact]
    public void Prestate_failure_keeps_priority_without_erasing_source_coverage()
    {
        var files = new StaticDataFixture(); var request = WarpSourceFixture.Request(files, 447,
            active: false, overheated: true); request["skills"]!["3435"] = 0;
        PropulsionFixture.Value(files, 447, 1350, 0);
        PropulsionFixture.Mutate(files, "typeDogma", 447, row =>
        {
            var effects = row["dogmaEffects"]!.AsArray();
            for (var i = effects.Count - 1; i >= 0; i--)
                if (effects[i]!["effectID"]!.GetValue<int>() is not (5934 or 13)) effects.RemoveAt(i);
        });
        using var fixture = new WarpSourceFixture("state-skill-source", files, request);
        var native = WarpSourceReference.Native(fixture); Assert.Null(native.Plan);
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", native.Error!.Code);
        Assert.NotEmpty(native.SkillDiagnostics); var state = Assert.Single(native.StateDiagnostics);
        Assert.Equal("tackle", state.InstanceId); Assert.Null(state.Details);
        Assert.Equal("Requested Overheated on a module with no declared overload effect.", state.Message);
        StateAssertions.Origins(fixture.Plan, native.StateDiagnostics);
        Assert.Equal("EVE_WARP_STRENGTH", Assert.Single(native.Coverage, c => c.EffectId == 5934).Error!.Code);
        var expected = WarpSourceReference.Run(fixture);
        WarpSourceReference.PublicRefusal(expected, "EVE_WARP_STRENGTH");
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", expected.Analysis!.Errors[0].Code);
        Assert.Equal(state.Message, expected.Analysis.Errors[0].Message);
        Assert.Equal(state.InstanceId, expected.Analysis.Errors[0].InstanceId);
        Assert.Null(expected.Analysis.Errors[0].Details);
        Assert.Equal(2, expected.Analysis.Errors.Count);
        var skill = Assert.Single(native.SkillDiagnostics);
        Assert.Equal("SKILL_REQUIRED", expected.Analysis.Errors[1].Code);
        Assert.Equal(skill.Code, expected.Analysis.Errors[1].Code);
        Assert.Equal(skill.Message, expected.Analysis.Errors[1].Message);
        Assert.Equal(skill.InstanceId, expected.Analysis.Errors[1].InstanceId);
        Assert.Equal(PropulsionReference.Serialize(skill.Details),
            PropulsionReference.Serialize(expected.Analysis.Errors[1].Details));
        WarpSourceReference.Application(fixture, expected); fixture.Complete();
    }

    private static void RemoveSkills(StaticDataFixture files, int type)
        => PropulsionFixture.Mutate(files, "typeDogma", type, row =>
        {
            var attributes = row["dogmaAttributes"]!.AsArray();
            for (var i = attributes.Count - 1; i >= 0; i--)
                if (attributes[i]!["attributeID"]!.GetValue<int>() is 182 or 183 or 184 or 1285 or 1289 or 1290
                    or 277 or 278 or 279 or 1286 or 1287 or 1288) attributes.RemoveAt(i);
        });

    private static void Refusal(WarpSourceFixture fixture, string code, string detail, string path)
    {
        var expected = WarpSourceReference.Run(fixture);
        WarpSourceReference.PublicRefusal(expected, code); Assert.Empty(expected.Analysis!.Errors);
        var native = WarpSourceReference.Application(fixture, expected); Assert.Null(native.Plan);
        var sourceRow = Assert.Single(native.Coverage, c => c.SourceId == "module.tackle" && c.EffectId is 39 or 5934);
        Assert.Equal(code, sourceRow.Error!.Code);
        Assert.Equal(EveOrdinaryEffectFailure.Declaration, sourceRow.Error.Category);
        var declaration = sourceRow.Error.Declaration!;
        Assert.Equal(code, declaration.Code); Assert.Equal(detail, declaration.Detail);
        Assert.Equal(path, declaration.Path); Assert.Null(declaration.ModifierIndex);
        Assert.Equal(path.StartsWith("effects[", StringComparison.Ordinal)
            ? EveDeclarativeFailure.Effect : EveDeclarativeFailure.Source, declaration.Category);
        Assert.NotNull(declaration.Source);
    }
}
