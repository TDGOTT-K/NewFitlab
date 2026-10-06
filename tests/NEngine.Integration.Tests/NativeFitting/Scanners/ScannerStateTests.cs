using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Scanners;

public sealed class ScannerStateTests
{
    public static IEnumerable<object[]> SkippedControls()
    {
        foreach (var type in new[] { 442, 443 })
            foreach (var online in new[] { false, true })
                foreach (var control in new[] { "metadata", "empty_modifier", "nonempty_modifier",
                    "negative", "missing", "unit" }) yield return [type, online, control];
    }

    [Theory]
    [MemberData(nameof(SkippedControls))]
    public void State_gate_skips_invalid_scanner_sources_without_running_Validate(
        int type, bool online, string control)
        => new ScannerFixture(type, active: false, online: online).Check(f =>
        {
            if (control == "metadata") f.Edit("dogmaEffects", f.Effect, r => r["isOffensive"] = true);
            else if (control.EndsWith("modifier")) f.Edit("dogmaEffects", f.Effect,
                r => r["modifierInfo"] = control == "empty_modifier" ? new JsonArray()
                    : new JsonArray(EffectFixture.Modifier(from: 6, target: 9)));
            else if (control == "unit") f.Edit("dogmaAttributes", 6, r => r["unitID"] = 1);
            else f.Edit("typeDogma", type, r =>
            {
                var value = ScannerBoundaryTests.Attribute(r, 6);
                if (control == "missing") r["dogmaAttributes"]!.AsArray().Remove(value);
                else value["value"] = -1d;
            });
            var (reference, plan, _) = ScannerComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            ScannerComparisons.NoScannerEdges(f, plan, EveOrdinaryEffectState.InactiveState);
        });

    [Theory]
    [InlineData(442, false)] [InlineData(442, true)]
    [InlineData(443, false)] [InlineData(443, true)]
    public void Active_wrapper_rejects_even_empty_modifierInfo_before_scanner_metadata(int type, bool empty)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                r["modifierInfo"] = empty ? new JsonArray()
                    : new JsonArray(EffectFixture.Modifier(from: 6, target: 9));
                r["isOffensive"] = true;
            });
            ScannerBoundaryTests.Failure(f, "STATIC_UTILITY_EFFECT", ScannerBoundaryTests.Wrapper);
        });

    [Theory]
    [InlineData(442)] [InlineData(443)]
    public void Nondefault_category2_inactive_effect_is_skipped_before_wrapper(int type)
        => new ScannerFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == f.Effect)!["isDefault"] = false);
            f.Edit("dogmaEffects", f.Effect, r => r["modifierInfo"] = new JsonArray());
            var (reference, plan, _) = ScannerComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors);
            ScannerComparisons.NoScannerEdges(f, plan, EveOrdinaryEffectState.InactiveState);
        });

    [Theory]
    [InlineData(442)] [InlineData(443)]
    public void Nondefault_category0_reaches_and_fails_the_original_wrapper(int type)
        => new ScannerFixture(type, active: false).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == f.Effect)!["isDefault"] = false);
            f.Edit("dogmaEffects", f.Effect, r => r["effectCategoryID"] = 0);
            ScannerBoundaryTests.Failure(f, "STATIC_UTILITY_EFFECT", ScannerBoundaryTests.Wrapper);
        });

    [Theory]
    [InlineData(442)] [InlineData(443)]
    public void Unresolved_active_state_keeps_first_error_and_complete_coverage(int type)
        => new ScannerFixture(type).Check(f =>
        {
            f.Edit("typeDogma", type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == f.Effect)!["isDefault"] = false);
            f.Edit("dogmaEffects", f.Effect, r => r["isOffensive"] = true);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("MODULE_ACTIVE_STATE_UNRESOLVED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            ScannerComparisons.Coverage(reference.Analysis, actual);
            var scanner = Assert.Single(actual.Coverage, c => c.SourceId == "module.scanner"
                && c.EffectId == f.Effect);
            Assert.Equal(EveOrdinaryEffectState.InactiveState, scanner.State); Assert.Null(scanner.Error);
        });

    [Theory]
    [InlineData(442, "missing")] [InlineData(442, "number")] [InlineData(442, "null")]
    [InlineData(443, "missing")] [InlineData(443, "number")] [InlineData(443, "null")]
    public void Malformed_name_has_frozen_wrapper_result_and_native_schema_refusal(int type, string control)
        => new ScannerFixture(type).Check(f =>
        {
            var original = f.Observe(); var graph = original.Snapshot!.Graph;
            var node = graph.Items.Single(i => i.Id == "module.scanner");
            f.Edit("dogmaEffects", f.Effect, r =>
            {
                if (control == "missing") r.Remove("name");
                else r["name"] = control == "number" ? JsonValue.Create(1) : null;
            });
            var raw = f.Files.Content.Where(p => Path.GetFileName(p.Key) == "dogmaEffects.jsonl")
                .SelectMany(p => StaticDataFixture.Lines(p.Value)).Select(l => JsonDocument.Parse(l).RootElement)
                .First(r => r.GetProperty("_key").GetInt32() == f.Effect);
            var error = Assert.Throws<EngineException>(() =>
                EveStaticUtilityActivation.Validate(graph, node, raw, true));
            Assert.Equal(control == "null" ? "STATIC_SCANNER_METADATA" : "STATIC_UTILITY_METADATA", error.Code);
            Assert.Equal(control == "null" ? ScannerBoundaryTests.Metadata
                : "Incomplete or malformed utility effect metadata.", error.Message);
            Assert.Null(error.Details); Assert.Null(error.Issues);
            f.Files.Seal(); var data = f.Files.Compile(); Assert.Null(data.Data);
            Assert.Equal(EveStaticDataFailure.Schema, data.Error!.Category);
            Assert.Equal("name", data.Error.Field); Assert.Equal(f.Effect, data.Error.Id);
            Assert.Equal(control == "missing" ? "Required object field is missing." : "Expected string.",
                data.Error.Detail);
        });
}
