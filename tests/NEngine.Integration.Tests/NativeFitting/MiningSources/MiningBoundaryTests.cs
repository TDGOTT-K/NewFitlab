using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MiningSources;

public sealed class MiningBoundaryTests
{
    internal const string Wrapper = "A default module operation without static modifier metadata is required.";
    internal const string Mismatch = "Pinned native mining laser metadata required.";
    internal const string Malformed = "Incomplete or malformed utility effect metadata.";
    internal static readonly string[] Fields = ["guid", "effectCategoryID", "durationAttributeID",
        "rangeAttributeID", "dischargeAttributeID", "isOffensive", "isAssistance", "isWarpSafe",
        "rangeChance", "electronicChance", "propulsionChance", "disallowAutoRepeat"];

    public static IEnumerable<object[]> Signatures()
    {
        foreach (var type in new[] { 483, 17482, 25266 })
            foreach (var field in Fields) yield return [type, field];
    }

    [Theory]
    [MemberData(nameof(Signatures))]
    public void Every_signature_mismatch_precedes_missing_role(int type, string field)
        => new MiningFixture(type).Check(f =>
        {
            RemoveRole(f);
            f.Edit("dogmaEffects", f.Effect, r => Change(r, field));
            Failure(f, "MINING_MODULE_EFFECT", Mismatch,
                field == "effectCategoryID" ? "MODULE_ACTIVE_STATE_UNRESOLVED" : null);
        });

    [Theory]
    [InlineData(483, true)] [InlineData(483, false)]
    [InlineData(17482, true)] [InlineData(17482, false)]
    [InlineData(25266, true)] [InlineData(25266, false)]
    public void Wrapper_rejects_present_modifierInfo_before_bad_guid(int type, bool empty)
        => new MiningFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                r["guid"] = 7;
                r["modifierInfo"] = empty ? new JsonArray()
                    : new JsonArray(EffectFixture.Modifier(from: 6, target: 9));
            });
            Failure(f, "STATIC_UTILITY_EFFECT", Wrapper);
        });

    [Theory]
    [InlineData(483)] [InlineData(17482)] [InlineData(25266)]
    public void Missing_role_has_exact_source_error_and_no_partial_plan(int type)
        => new MiningFixture(type).Check(f =>
        {
            RemoveRole(f);
            Failure(f, "MINING_MODULE_ROLE", "A sourced mining, ice or eligible gas harvesting skill is required.");
            Assert.Same(f.Plan.Instances.Single(i => i.Id == "module.miner").TypeSource,
                f.Actual!.Error!.Declaration!.Source);
            Assert.Equal("module.miner/requiredSkills", f.Actual.Error.Declaration.Path);
        });

    [Theory]
    [InlineData(483)] [InlineData(25266)]
    public void Effect_and_real_sourced_role_must_match(int type)
        => new MiningFixture(type).Check(f =>
        {
            if (type == 25266)
                f.Edit("typeDogma", type, r => Attribute(r, 182)["value"] = 3386d);
            else
            {
                f.IncludeEffect(2726);
                f.Edit("typeDogma", type, r => r["dogmaEffects"]!.AsArray()
                    .Single(e => e!["effectID"]!.GetValue<int>() == 67)!["effectID"] = 2726);
            }
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code); Assert.Null(actual.Plan);
            Assert.Equal("STATIC_UTILITY_ROLE", actual.Error!.Code);
            MiningComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("Mining effect and required skill role differ.", actual.Error.Declaration!.Detail);
        });

    [Theory]
    [InlineData(483)] [InlineData(17482)] [InlineData(25266)]
    public void Nondefault_category2_state_gate_precedes_present_modifier_metadata(int type)
        => new MiningFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == f.Effect)!["isDefault"] = false);
            f.Edit("dogmaEffects", f.Effect, r => r["modifierInfo"] = new JsonArray());
            var (_, plan, _) = MiningComparisons.Compare(f);
            MiningComparisons.NoMiningEdges(f, plan, EveOrdinaryEffectState.InactiveState);
        });

    [Theory]
    [InlineData(483)] [InlineData(17482)] [InlineData(25266)]
    public void Inactive_state_skips_invalid_signature_and_role(int type)
        => new MiningFixture(type, active: false).Check(f =>
        {
            RemoveRole(f); f.Edit("dogmaEffects", f.Effect, r => r["guid"] = "wrong");
            var (reference, plan, _) = MiningComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors);
            MiningComparisons.NoMiningEdges(f, plan, EveOrdinaryEffectState.InactiveState);
        });

    [Theory]
    [InlineData(483)] [InlineData(17482)] [InlineData(25266)]
    public void Utility_source_admission_does_not_run_Sample_value_guards(int type)
        => new MiningFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => Attribute(r, 77)["value"] = -1d);
            f.Admit(); var reference = f.Observe();
            var graph = reference.Snapshot!.Graph; var module = graph.Items.Single(i => i.Id == "module.miner");
            EveStaticUtilityActivation.Validate(graph, module, Raw(f), true);
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); MiningComparisons.NoMiningEdges(f, actual.Plan!,
                EveOrdinaryEffectState.InactiveState);
            var error = Assert.Throws<EngineException>(() => MiningModules.Sample(graph, "miner"));
            Assert.Equal("MINING_MODULE_ATTRIBUTE", error.Code);
        });

    [Theory]
    [InlineData(483, "guid")] [InlineData(25266, "guid")]
    [InlineData(483, "rangeChance")] [InlineData(25266, "isOffensive")]
    public void Malformed_raw_signatures_translate_to_original_wrapper_error(int type, string field)
        => new MiningFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r.Remove(field));
            Failure(f, "STATIC_UTILITY_METADATA", Malformed);
        });

    [Theory]
    [InlineData(483)] [InlineData(25266)]
    public void Earlier_guid_mismatch_short_circuits_later_missing_field(int type)
        => new MiningFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => { r["guid"] = "wrong"; r.Remove("isOffensive"); });
            Failure(f, "MINING_MODULE_EFFECT", Mismatch);
        });

    [Theory]
    [InlineData(483)] [InlineData(17482)] [InlineData(25266)]
    public void Real_prerequisite_failure_remains_global_first_error(int type)
        => new MiningFixture(type).Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove(f.Skill.ToString());
            f.Edit("dogmaEffects", f.Effect, r => r["guid"] = "wrong");
            Failure(f, "MINING_MODULE_EFFECT", Mismatch, "SKILL_REQUIRED");
        });

    [Fact]
    public void Mismatched_data_binding_never_publishes_partial_coverage()
        => new MiningFixture().Check(f =>
        {
            f.Admit(); var other = new MiningFixture();
            other.Edit("typeDogma", 483, r => Attribute(r, 77)["value"] = 1d); other.Admit();
            var result = EveOrdinaryEffectApplication.Compile(f.Plan, other.Data); f.Actual = result;
            Assert.Null(result.Plan); Assert.Equal("DATA_BINDING", result.Error!.Code);
            Assert.Empty(result.Coverage); Assert.Empty(result.SemanticBindings);
        });

    internal static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static void RemoveRole(MiningFixture f) => f.Edit("typeDogma", f.Type, r =>
    {
        var values = r["dogmaAttributes"]!.AsArray();
        foreach (var a in values.Where(a => a!["attributeID"]!.GetValue<int>()
            is 182 or 183 or 184 or 1285 or 1289 or 1290).ToArray()) values.Remove(a);
    });

    private static void Change(JsonObject row, string field)
    {
        if (field == "guid") row[field] = "wrong";
        else if (Fields.ToList().IndexOf(field) >= 5) row[field] = true;
        else row[field] = 999;
    }

    internal static JsonElement Raw(MiningFixture f) => f.Files.Content
        .Where(p => Path.GetFileName(p.Key) == "dogmaEffects.jsonl")
        .SelectMany(p => StaticDataFixture.Lines(p.Value)).Select(l => JsonDocument.Parse(l).RootElement)
        .First(r => r.GetProperty("_key").GetInt32() == f.Effect);

    internal static void Failure(MiningFixture f, string code, string message, string? global = null)
    {
        f.Admit(); var reference = f.Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
        Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code); Assert.Null(actual.Plan);
        Assert.Equal(global ?? code, actual.Error!.Code);
        MiningComparisons.Coverage(reference.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.miner" && c.EffectId == f.Effect);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Null(row.TargetCount);
        Assert.Equal(code, row.Error!.Code); Assert.Equal(message, row.Error.Declaration!.Detail);
        var expected = Assert.Single(reference.Analysis.Coverage,
            c => c.SourceId == row.SourceId && c.EffectId == f.Effect);
        Assert.Equal(code, expected.Reason);
        Assert.Same(f.Data.Effects.Single(e => e.Record.Id == f.Effect).Record, row.EffectSource);
        Assert.NotEmpty(row.Error.Declaration.Source!.Sources);
        if (global is null) Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
    }
}
