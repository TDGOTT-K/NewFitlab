using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Exploration;

public sealed class ExplorationBoundaryTests
{
    private static string Code(int type) => type == 25861 ? "SALVAGE_MODULE_EFFECT" : "HACKING_EFFECT";
    private static string Message(int type) => type == 25861
        ? "Complete reviewed native salvaging metadata required." : "Native analyzer effect metadata required.";
    private const string Malformed = "Incomplete or malformed utility effect metadata.";

    public static IEnumerable<object[]> GuidCases()
    {
        foreach (var type in new[] { 22175, 22177, 25861 })
            foreach (var kind in new[] { "missing", "null", "wrong", "number" }) yield return [type, kind];
    }

    public static IEnumerable<object[]> IntCases()
    {
        foreach (var type in new[] { 22175, 22177, 25861 })
            foreach (var field in new[] { "durationAttributeID", "rangeAttributeID", "dischargeAttributeID" })
                foreach (var missing in new[] { false, true }) yield return [type, field, missing];
    }

    public static IEnumerable<object[]> FlagCases()
    {
        foreach (var type in new[] { 22175, 22177, 25861 })
            foreach (var field in new[] { "isOffensive", "isAssistance", "isWarpSafe", "rangeChance",
                "electronicChance", "propulsionChance", "disallowAutoRepeat" })
                foreach (var missing in new[] { false, true }) yield return [type, field, missing];
    }

    [Theory, MemberData(nameof(GuidCases))]
    public void Guid_missing_null_wrong_and_malformed_keep_distinct_errors(int type, string kind)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                if (kind == "missing") r.Remove("guid");
                else r["guid"] = kind == "null" ? null : kind == "number" ? JsonValue.Create(1)
                    : JsonValue.Create("effects.Unknown");
            });
            var malformed = kind == "number" || type == 25861 && kind == "missing";
            Failure(f, malformed ? "STATIC_UTILITY_METADATA" : Code(type), malformed ? Malformed : Message(type));
        });

    [Theory, MemberData(nameof(IntCases))]
    public void Ordered_optional_int_reads_distinguish_missing_from_wrong(int type, string field, bool missing)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                if (missing) r.Remove(field); else r[field] = field == "dischargeAttributeID" ? 73 : 6;
            });
            Failure(f, missing ? "STATIC_UTILITY_METADATA" : Code(type), missing ? Malformed : Message(type));
        });

    [Theory, MemberData(nameof(FlagCases))]
    public void Each_ordered_false_flag_preserves_mismatch_or_malformed(int type, string field, bool missing)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => { if (missing) r.Remove(field); else r[field] = true; });
            Failure(f, missing ? "STATIC_UTILITY_METADATA" : Code(type), missing ? Malformed : Message(type));
        });

    [Theory]
    [InlineData(22175)] [InlineData(22177)] [InlineData(25861)]
    public void Present_wrong_flag_kind_uses_wrapper_malformed(int type)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["isOffensive"] = 1);
            Failure(f, "STATIC_UTILITY_METADATA", Malformed);
        });

    [Theory]
    [InlineData(22175)] [InlineData(22177)] [InlineData(25861)]
    public void Wrong_category_retains_state_first_error_and_exact_coverage_refusal(int type)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["effectCategoryID"] = 999);
            Failure(f, Code(type), Message(type), stateFailure: true);
        });

    [Theory]
    [InlineData(22175)] [InlineData(22177)] [InlineData(25861)]
    public void Empty_modifier_wrapper_precedes_role_and_signature(int type)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => { r["modifierInfo"] = new JsonArray(); r.Remove("guid"); });
            f.Edit("types", type, r => r["groupID"] = 38);
            Failure(f, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        });

    [Theory]
    [InlineData(22175)] [InlineData(22177)] [InlineData(25861)]
    public void Admitted_group_control_rejects_role_before_malformed_guid(int type)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("types", type, r => r["groupID"] = 38);
            f.Edit("dogmaEffects", f.Effect, r => r["guid"] = 1);
            Failure(f, "STATIC_UTILITY_ROLE", type == 25861 ? "Salvager group and skill required."
                : "Analyzer group required.");
        });

    [Fact]
    public void Salvager_direct_skill_control_is_normally_admitted_and_independent()
        => new ExplorationFixture(25861).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r =>
            {
                var attributes = r["dogmaAttributes"]!.AsArray();
                var ids = new[] { 182, 183, 184, 1285, 1289, 1290 };
                foreach (var value in attributes.Where(a => ids.Contains(a!["attributeID"]!.GetValue<int>())).ToArray())
                    attributes.Remove(value);
            });
            Failure(f, "STATIC_UTILITY_ROLE", "Salvager group and skill required.");
        });

    [Theory]
    [InlineData(22175)] [InlineData(22177)]
    public void Analyzer_only_name_guard_precedes_later_missing_int(int type)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => { r["name"] = "wrong-name"; r.Remove("durationAttributeID"); });
            Failure(f, Code(type), Message(type));
        });

    [Fact]
    public void Salvager_does_not_invent_an_analyzer_name_guard()
        => new ExplorationFixture(25861).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["name"] = "controlled-other-name");
            var (_, plan, _) = ExplorationComparisons.Compare(f); ExplorationComparisons.NoTargetEdges(f, plan);
        });

    [Theory]
    [InlineData(22175, "guid", "durationAttributeID")]
    [InlineData(22177, "guid", "durationAttributeID")]
    [InlineData(25861, "guid", "durationAttributeID")]
    [InlineData(22175, "durationAttributeID", "dischargeAttributeID")]
    [InlineData(22177, "durationAttributeID", "dischargeAttributeID")]
    [InlineData(25861, "durationAttributeID", "dischargeAttributeID")]
    [InlineData(22175, "isOffensive", "isAssistance")]
    [InlineData(22177, "isOffensive", "isAssistance")]
    [InlineData(25861, "isOffensive", "isAssistance")]
    public void Earlier_mismatch_wins_over_later_malformed_read(int type, string first, string later)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                r[first] = first == "guid" ? JsonValue.Create("effects.Unknown")
                    : first == "isOffensive" ? JsonValue.Create(true) : JsonValue.Create(6);
                r.Remove(later);
            });
            Failure(f, Code(type), Message(type));
        });

    [Theory]
    [InlineData(22175)] [InlineData(22177)] [InlineData(25861)]
    public void Inactive_state_hides_malformed_inner_signature(int type)
        => new ExplorationFixture(type, active: false).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["guid"] = 1);
            var (_, plan, _) = ExplorationComparisons.Compare(f);
            ExplorationComparisons.NoTargetEdges(f, plan, active: false);
        });

    [Theory]
    [InlineData(22175)] [InlineData(22177)] [InlineData(25861)]
    public void Nondefault_active_state_error_precedes_inner_validation(int type)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == f.Effect)!["isDefault"] = false);
            f.Edit("dogmaEffects", f.Effect, r => r["guid"] = 1);
            f.Admit(); var reference = f.Observe(); var actual = ExplorationComparisons.Native(f);
            Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            ExplorationComparisons.Coverage(reference.Analysis, actual);
            var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.exploration" && c.EffectId == f.Effect);
            Assert.Equal(EveOrdinaryEffectState.InactiveState, row.State); Assert.Null(row.Error);
        });

    [Fact]
    public void Unknown_empty_and_public_generic_adapter_refusal_remain()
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
        var row = Assert.Single(result.Coverage, c => c.SourceId == "module.a" && c.EffectId == 999998);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Same(result.Error, row.Error);
        Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == 999998).Record, row.EffectSource);
        var generic = EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, "module.a", 999998);
        Assert.Null(generic.Error); Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion!.State);
        Assert.Empty(generic.Expansion.Edges);
    }

    private static void Failure(ExplorationFixture f, string code, string detail, bool stateFailure = false)
    {
        f.Admit(); var reference = f.Observe(); var actual = ExplorationComparisons.Native(f);
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code); Assert.Null(actual.Plan);
        ExplorationComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.exploration" && c.EffectId == f.Effect);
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
        Assert.Equal($"effects[{f.Effect}]", declaration.Path); Assert.Null(declaration.ModifierIndex);
        Assert.Equal(EveDeclarativeFailure.Effect, declaration.Category);
        Assert.Same(f.Data.Effects.Single(e => e.Record.Id == f.Effect).Record, declaration.Source);
        ExplorationComparisons.Sources(f);
    }
}
