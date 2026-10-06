using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Scanners;

public sealed class ScannerBoundaryTests
{
    internal const string Metadata =
        "Scanner group, skill or complete activation signature differs from verified source.";
    internal const string Wrapper = "A default module operation without static modifier metadata is required.";

    public static IEnumerable<object[]> RequiredAttributes()
    {
        foreach (var type in new[] { 442, 443 })
            foreach (var attribute in type == 442 ? new[] { 6, 73, 126 } : new[] { 6, 73, 125, 510 })
                yield return [type, attribute];
    }

    public static IEnumerable<object[]> MetadataFields()
    {
        foreach (var type in new[] { 442, 443 })
            foreach (var field in new[] { "name", "effectCategoryID", "dischargeAttributeID",
                "durationAttributeID", "rangeAttributeID", "falloffAttributeID", "rangeChance",
                "electronicChance", "propulsionChance", "isAssistance", "isOffensive", "isWarpSafe",
                "disallowAutoRepeat", "resistanceAttributeID", "fittingUsageChanceAttributeID", "distribution" })
                yield return [type, field];
    }

    [Theory]
    [MemberData(nameof(MetadataFields))]
    public void Exact_active_signature_precedes_bad_parameter_values(int type, string field)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                if (field == "name") r[field] = "wrong-scanner";
                else if (field.EndsWith("Chance") || field.StartsWith("is") || field == "disallowAutoRepeat")
                    r[field] = true;
                else r[field] = 999;
            });
            f.Edit("typeDogma", type, r => Attribute(r, 6)["value"] = -1d);
            if (field == "effectCategoryID")
            {
                f.Admit(); var reference = f.Observe();
                var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
                f.Actual = actual;
                Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
                Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
                ScannerComparisons.Coverage(reference.Analysis, actual);
                var scanner = Assert.Single(actual.Coverage,
                    c => c.SourceId == "module.scanner" && c.EffectId == f.Effect);
                var expected = Assert.Single(reference.Analysis.Coverage,
                    c => c.SourceId == "module.scanner" && c.EffectId == f.Effect);
                Assert.Equal("unsupported_static", expected.Status);
                Assert.Equal(EveOrdinaryEffectState.Unsupported, scanner.State);
            }
            else Failure(f, "STATIC_SCANNER_METADATA", Metadata);
        });

    [Theory]
    [MemberData(nameof(RequiredAttributes))]
    public void Every_unit_is_required_for_active_source(int type, int attribute)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = attribute is 6 or 73 ? 1 : 2);
            AttributeFailure(f, attribute);
            Assert.Same(f.Plan.Definitions.Single(d => d.Record.Id == attribute).Record,
                f.Actual!.Error!.Declaration!.Source);
        });

    [Theory]
    [MemberData(nameof(RequiredAttributes))]
    public void Missing_explicit_parameters_cannot_use_definition_defaults(int type, int attribute)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, attribute)));
            AttributeFailure(f, attribute);
        });

    [Theory]
    [MemberData(nameof(RequiredAttributes))]
    public void Negative_parameters_are_exact_attribute_failures(int type, int attribute)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = -1d);
            AttributeFailure(f, attribute);
        });

    [Theory]
    [MemberData(nameof(RequiredAttributes))]
    public void Value_failure_precedes_definition_unit_and_keeps_input_source(int type, int attribute)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = -1d);
            f.Edit("dogmaAttributes", attribute, r => r["unitID"] = attribute is 6 or 73 ? 1 : 2);
            AttributeFailure(f, attribute);
            Assert.Same(f.Plan.Instances.Single(i => i.Id == "module.scanner").Attributes[attribute].Source,
                f.Actual!.Error!.Declaration!.Source);
        });

    [Theory]
    [InlineData(442)] [InlineData(443)]
    public void Zero_duration_is_rejected(int type)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, 73)["value"] = 0d);
            AttributeFailure(f, 73);
        });

    [Theory]
    [InlineData(442, 6)] [InlineData(442, 126)]
    [InlineData(443, 6)] [InlineData(443, 125)] [InlineData(443, 510)]
    public void Zero_cost_range_and_shipscan_falloff_are_legal(int type, int attribute)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, attribute)["value"] = 0d);
            var (reference, plan, _) = ScannerComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); ScannerComparisons.NoScannerEdges(f, plan);
        });

    [Theory]
    [InlineData(442, 6, 73)] [InlineData(442, 73, 126)]
    [InlineData(443, 6, 73)] [InlineData(443, 73, 125)] [InlineData(443, 125, 510)]
    public void Ordered_parameters_stop_before_later_failures(int type, int first, int later)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r =>
            {
                Attribute(r, first)["value"] = -1d;
                r["dogmaAttributes"]!.AsArray().Remove(Attribute(r, later));
            });
            AttributeFailure(f, first);
        });

    [Theory]
    [InlineData(442)] [InlineData(443)]
    public void Module_group_is_part_of_the_source_signature(int type)
        => new ScannerFixture(type).Check(f =>
        {
            var group = type == 442 ? 48 : 47;
            f.IncludeGroup(group);
            f.Edit("types", type, r => r["groupID"] = group);
            Failure(f, "STATIC_SCANNER_METADATA", Metadata);
        });

    [Theory]
    [InlineData(442)] [InlineData(443)]
    public void Basic_skill_must_be_directly_named_by_module(int type)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaAttributes"]!.AsArray()
                .Single(a => a!["value"]!.GetValue<double>() == 3426)!["value"] = 3310d);
            Failure(f, "STATIC_SCANNER_METADATA", Metadata);
        });

    [Theory]
    [InlineData(442)] [InlineData(443)]
    public void Missing_training_keeps_global_priority_and_full_ordered_diagnostics(int type)
        => new ScannerFixture(type).Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("3426");
            f.Edit("dogmaEffects", f.Effect, r => r["isOffensive"] = true);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            ScannerComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("STATIC_SCANNER_METADATA", Assert.Single(actual.Coverage,
                c => c.SourceId == "module.scanner" && c.EffectId == f.Effect).Error!.Code);
        });

    [Fact]
    public void Changed_data_binding_has_no_plan_or_effect_coverage()
        => new ScannerFixture().Check(f =>
        {
            f.Admit(); var changed = new ScannerFixture();
            changed.Edit("typeDogma", 442, r => Attribute(r, 126)["value"] = 17d); changed.Admit();
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, changed.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("DATA_BINDING", actual.Error!.Code);
            Assert.Empty(actual.Coverage); Assert.Empty(actual.SemanticBindings);
        });

    internal static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static void AttributeFailure(ScannerFixture f, int attribute)
    {
        Failure(f, "STATIC_SCANNER_ATTRIBUTE",
            "Explicit finite scanner parameter with correct unit required: module.scanner/" + attribute);
        Assert.Equal("module.scanner/" + attribute, f.Actual!.Error!.Declaration!.Path);
    }

    internal static void Failure(ScannerFixture f, string code, string detail)
    {
        f.Admit(); var reference = f.Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
        Assert.Null(actual.Plan); Assert.Equal(code, actual.Error!.Code);
        Assert.Equal(detail, actual.Error.Declaration!.Detail);
        ScannerComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.scanner" && c.EffectId == f.Effect);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Equal(code, row.Error!.Code);
        Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
        Assert.Same(f.Data.Effects.Single(e => e.Record.Id == f.Effect).Record, row.EffectSource);
        Assert.NotEmpty(actual.Error.Declaration.Source!.Sources);
    }
}
