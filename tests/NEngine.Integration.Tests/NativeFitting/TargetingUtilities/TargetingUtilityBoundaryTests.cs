using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.TargetingUtilities;

public sealed class TargetingUtilityBoundaryTests
{
    private const string Metadata =
        "Reviewed fitted module group, skill and complete source activation signature required.";

    public static IEnumerable<object[]> Attributes()
    {
        foreach (var type in new[] { 581, 1182, 4250 })
            foreach (var attribute in Required(type)) yield return [type, attribute];
    }

    public static IEnumerable<object[]> MetadataCases()
    {
        foreach (var type in new[] { 581, 1182, 4250 })
            foreach (var field in new[] { "name", "effectCategoryID", "durationAttributeID",
                "dischargeAttributeID", "rangeChance", "electronicChance", "propulsionChance", "isAssistance",
                "isOffensive", "isWarpSafe", "disallowAutoRepeat", "falloffAttributeID", "distribution" })
                yield return [type, field];
    }

    [Theory, MemberData(nameof(MetadataCases))]
    public void Active_metadata_signature_is_complete_and_precedes_bad_source(int type, string field)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r[field] = field == "name" ? JsonValue.Create("wrong-name")
                : field.EndsWith("Chance") || field.StartsWith("is") || field == "disallowAutoRepeat"
                    ? JsonValue.Create(true) : JsonValue.Create(999));
            Value(f, 6, -1); Failure(f, "TARGETING_UTILITY_METADATA", Metadata,
                stateFailure: field == "effectCategoryID");
        });

    [Theory]
    [InlineData(581)] [InlineData(1182)] [InlineData(4250)]
    public void Empty_modifier_array_is_rejected_by_wrapper_before_inner_metadata(int type)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                r["modifierInfo"] = new JsonArray(); r["name"] = "wrong-name";
            });
            Failure(f, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        });

    [Theory]
    [InlineData(581)] [InlineData(1182)] [InlineData(4250)]
    public void Direct_skill_and_family_are_required(int type)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            f.Edit("types", type, r => r["groupID"] = 38);
            f.Edit("dogmaEffects", f.Effect, r => r["name"] = "wrong-name");
            Failure(f, "TARGETING_UTILITY_METADATA", Metadata);
        });

    [Theory]
    [InlineData(581)] [InlineData(1182)] [InlineData(4250)]
    public void Missing_direct_prerequisite_is_an_independent_admitted_control(int type)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r =>
            {
                var attributes = r["dogmaAttributes"]!.AsArray();
                var ids = new[] { 182, 183, 184, 1285, 1289, 1290 };
                foreach (var value in attributes.Where(a => ids.Contains(a!["attributeID"]!.GetValue<int>())).ToArray())
                    attributes.Remove(value);
            });
            Failure(f, "TARGETING_UTILITY_METADATA", Metadata);
        });

    [Theory, MemberData(nameof(Attributes))]
    public void Missing_explicit_values_cannot_use_declared_defaults(int type, int attribute)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, attribute)));
            AttributeFailure(f, attribute);
        });

    [Theory, MemberData(nameof(Attributes))]
    public void Required_units_preserve_exact_definition_source(int type, int attribute)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = Unit(attribute) == 1 ? 2 : 1);
            AttributeFailure(f, attribute);
            Assert.Same(f.Plan.Definitions.Single(d => d.Record.Id == attribute).Record,
                f.Actual!.Error!.Declaration!.Source);
        });

    [Theory, MemberData(nameof(Attributes))]
    public void Value_failure_precedes_wrong_unit_with_input_identity(int type, int attribute)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            Value(f, attribute, -1);
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = Unit(attribute) == 1 ? 2 : 1);
            AttributeFailure(f, attribute);
            Assert.Same(f.Plan.Instances.Single(i => i.Id == "module.utility").Attributes[attribute].Source,
                f.Actual!.Error!.Declaration!.Source);
        });

    [Theory]
    [InlineData(581)] [InlineData(1182)] [InlineData(4250)]
    public void Zero_cycle_keeps_original_positive_validation(int type)
        => new TargetingUtilityFixture(type).Check(f => { Value(f, 73, 0); AttributeFailure(f, 73); });

    [Theory]
    [InlineData(1.5)] [InlineData(100001)] [InlineData(-1)]
    public void Auto_count_is_integral_and_bounded_by_frozen_validation(double value)
        => new TargetingUtilityFixture(1182).Check(f => { Value(f, 235, value); AttributeFailure(f, 235); });

    [Theory]
    [InlineData(581, 6, 73)] [InlineData(1182, 73, 143)] [InlineData(1182, 143, 235)]
    [InlineData(4250, 73, 54)] [InlineData(4250, 54, 1045)]
    public void Earlier_attribute_failure_retains_order(int type, int first, int later)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            Value(f, first, -1); Value(f, later, -1); AttributeFailure(f, first);
        });

    [Theory]
    [InlineData(581)] [InlineData(1182)] [InlineData(4250)]
    public void Inactive_gate_hides_bad_inner_metadata_and_values(int type)
        => new TargetingUtilityFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["name"] = "wrong-name"); Value(f, 6, -1);
            f.Admit(); var reference = f.Observe(); Assert.Null(reference.Failure);
            var actual = TargetingUtilityComparisons.Native(f);
            Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
            TargetingUtilityComparisons.Coverage(reference.Analysis, actual);
            var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.utility" && c.EffectId == f.Effect);
            Assert.Equal(EveOrdinaryEffectState.InactiveState, row.State);
            Assert.Null(row.Error); Assert.Null(row.TargetCount);
        });

    [Theory]
    [InlineData(581)] [InlineData(1182)] [InlineData(4250)]
    public void Nondefault_active_state_rejection_precedes_bad_metadata(int type)
        => new TargetingUtilityFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == f.Effect)!["isDefault"] = false);
            f.Edit("dogmaEffects", f.Effect, r => r["name"] = "wrong-name");
            f.Admit(); var reference = f.Observe(); var actual = TargetingUtilityComparisons.Native(f);
            Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            TargetingUtilityComparisons.Coverage(reference.Analysis, actual);
            var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.utility" && c.EffectId == f.Effect);
            Assert.Equal(EveOrdinaryEffectState.InactiveState, row.State); Assert.Null(row.Error);
        });

    [Fact]
    public void Unknown_empty_and_public_generic_adapter_are_not_opened()
    {
        var files = EffectFixture.Control(999998, []);
        var rows = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("typeDogma")])
            .Select(line => JsonNode.Parse(line)!.AsObject()).ToArray();
        rows.Single(r => r["_key"]!.GetValue<int>() == 20)["dogmaEffects"] = new JsonArray(
            new JsonObject { ["effectID"] = 999998, ["isDefault"] = true });
        InstanceFixture.Rows(files, "typeDogma", rows);
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", result.Error!.Code);
        var generic = EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, "module.a", 999998);
        Assert.Null(generic.Error); Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion!.State);
        Assert.Empty(generic.Expansion.Edges);
    }

    private static int[] Required(int type) => type == 581 ? [6, 73]
        : type == 1182 ? [6, 73, 143, 235] : [6, 73, 54, 1045];
    private static int Unit(int attribute)
        => attribute switch { 6 => 114, 73 => 101, 235 => 139, 1045 => 10, _ => 1 };
    private static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;
    private static void Value(TargetingUtilityFixture f, int attribute, double value)
        => f.Edit("typeDogma", f.Type, r => Attribute(r, attribute)["value"] = value);
    private static void AttributeFailure(TargetingUtilityFixture f, int attribute)
        => Failure(f, "TARGETING_UTILITY_ATTRIBUTE",
            "Explicit finite source parameter with correct unit required: module.utility/" + attribute, attribute);

    private static void Failure(TargetingUtilityFixture f, string code, string detail, int? attribute = null,
        bool stateFailure = false)
    {
        f.Admit(); var reference = f.Observe(); var actual = TargetingUtilityComparisons.Native(f);
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        Assert.Null(actual.Plan);
        TargetingUtilityComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.utility" && c.EffectId == f.Effect);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Null(row.TargetCount);
        var error = Assert.IsType<EveOrdinaryEffectError>(row.Error); Assert.Equal(code, error.Code);
        if (stateFailure)
        {
            Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            Assert.Equal(EveOrdinaryEffectFailure.State, actual.Error.Category);
            Assert.Null(actual.Error.Declaration); Assert.Null(actual.Error.CoverageIndex);
        }
        else Assert.Same(actual.Error, error);
        Assert.Equal(actual.Coverage.ToList().IndexOf(row), error.CoverageIndex);
        Assert.Equal(EveOrdinaryEffectFailure.Declaration, error.Category);
        var declaration = Assert.IsType<EveDeclarativeEffectError>(error.Declaration);
        Assert.Equal(code, declaration.Code); Assert.Equal(detail, declaration.Detail);
        Assert.Equal(attribute is null ? $"effects[{f.Effect}]" : "module.utility/" + attribute, declaration.Path);
        Assert.Null(declaration.ModifierIndex);
        Assert.Equal(attribute is null ? EveDeclarativeFailure.Effect : EveDeclarativeFailure.Source,
            declaration.Category); TargetingUtilityComparisons.Sources(f);
    }
}
