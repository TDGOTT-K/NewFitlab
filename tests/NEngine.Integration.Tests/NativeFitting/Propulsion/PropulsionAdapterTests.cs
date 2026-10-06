using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Propulsion;

public sealed class PropulsionAdapterTests
{
    [Fact] public void Recorded_attribute_20() => ReplayAttribute(20);
    [Fact] public void Recorded_attribute_567() => ReplayAttribute(567);
    [Fact] public void Recorded_attribute_796() => ReplayAttribute(796);
    [Fact] public void Recorded_attribute_4() => ReplayAttribute(4);
    [Fact] public void Recorded_attribute_37() => ReplayAttribute(37);
    [Fact] public void Recorded_attribute_554() => ReplayAttribute(554);
    [Fact] public void Recorded_attribute_552() => ReplayAttribute(552);

    private static void ReplayAttribute(int attribute)
    {
        using var corpus = PropulsionFormulaTests.Corpus();
        var rows = corpus.RootElement.GetProperty("Cases").EnumerateArray().Where(row =>
        {
            var label = row.GetProperty("Label").GetString()!;
            return label == "missing-" + attribute || label == "unit-" + attribute
                || label == "definition-" + attribute || label.StartsWith("value-" + attribute + "-",
                    StringComparison.Ordinal);
        }).ToArray();
        Assert.Equal(attribute is 554 or 552 ? 7 : 14, rows.Length);
        foreach (var row in rows)
        {
            var type = row.GetProperty("TypeId").GetInt32(); var label = row.GetProperty("Label").GetString()!;
            var sourceType = attribute is 4 or 37 or 552 ? 587 : type;
            var files = new StaticDataFixture(); var early = false;
            if (label.StartsWith("missing-", StringComparison.Ordinal))
                PropulsionFixture.Value(files, sourceType, attribute, null);
            else if (label.StartsWith("unit-", StringComparison.Ordinal))
                PropulsionFixture.Mutate(files, "dogmaAttributes", attribute, value => value["unitID"] = -1);
            else if (label.StartsWith("definition-", StringComparison.Ordinal))
                PropulsionFixture.RemoveDefinition(files, attribute);
            else
            {
                var value = PropulsionFormulaTests.FromBits(label[(label.LastIndexOf('-') + 1)..]);
                if (double.IsFinite(value)) PropulsionFixture.Value(files, sourceType, attribute, value);
                else
                {
                    // JSON has no NaN token: exercise genuine numeric overflow at data admission,
                    // retaining the original helper NaN/Infinity bits separately without claiming identity.
                    PropulsionFixture.Value(files, sourceType, attribute, 1e308);
                    foreach (var path in files.Content.Keys.ToArray())
                        files.Content[path] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files.Content[path])
                            .Replace("1E+308", "1e400", StringComparison.Ordinal));
                    early = true;
                }
            }
            using var fixture = new PropulsionFixture($"helper-{type}-{label}", files,
                PropulsionFixture.Natural(files, type));
            fixture.Write("original-helper-control.json", row);
            if (label.StartsWith("unit-", StringComparison.Ordinal)
                || label.StartsWith("definition-", StringComparison.Ordinal) || early)
            {
                Assert.Null(fixture.Admission.Data); Assert.Null(fixture.Instances);
                Assert.Equal(early ? EveStaticDataFailure.NonFinite
                    : label.StartsWith("unit-", StringComparison.Ordinal) ? EveStaticDataFailure.Schema
                        : EveStaticDataFailure.MissingReference, fixture.Admission.Error!.Category);
                Assert.NotEmpty(fixture.Admission.Error.Path); Assert.True(fixture.Admission.Error.Line > 0);
                fixture.Write("boundary-classification.json", new { originalHelper = row,
                    actual = fixture.Admission.Error,
                    boundary = "Earlier real data admission; no fabricated instance" });
                fixture.Complete();
                continue;
            }
            Assert.Null(fixture.Admission.Error);
            if (attribute == 4 && label == "value-4-bff0000000000000")
            {
                Assert.Null(fixture.Instances!.Plan);
                Assert.Equal(EveFitInstanceFailure.DataSource, fixture.Instances.Error!.Category);
                Assert.Equal("/data/types/587/mass", fixture.Instances.Error.Path);
                PropulsionReference.Sources(fixture, fixture.Instances.Error.Source!);
                fixture.Complete();
                continue;
            }
            Assert.Null(fixture.Instances!.Error);
            var expected = PropulsionReference.Run(fixture);
            var actual = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
            fixture.Write("native-application.json", actual);
            Assert.NotNull(expected.Analysis); Assert.Null(expected.AnalyzeFailure);
            PropulsionReference.Coverage(fixture, expected.Analysis!, actual);
            var coverage = Assert.Single(actual.Coverage,
                c => c.SourceId == "module.propulsion" && c.EffectId == row.GetProperty("EffectId").GetInt32());
            if (row.GetProperty("Exception").ValueKind == JsonValueKind.Null)
            {
                Assert.Null(expected.CompileFailure); Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
                var expansion = Assert.Single(actual.Plan.Expansions,
                    e => e.SourceId == "module.propulsion" && e.EffectId == coverage.EffectId);
                Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, expansion.State);
                PropulsionReference.Edges(expected.Snapshot!.Graph.Modifiers.Where(e =>
                    e.SourceId == "module.propulsion" && e.EffectId == coverage.EffectId).ToArray(), expansion.Edges);
                Assert.Equal(type == 439 ? 2 : 3, coverage.TargetCount);
            }
            else
            {
                Assert.Equal("EVE_COMPILE_COVERAGE", Assert.IsType<EngineException>(expected.CompileFailure).Code);
                Assert.Null(actual.Plan); Assert.Equal(EveOrdinaryEffectState.Unsupported, coverage.State);
                Assert.Equal(row.GetProperty("Exception").GetProperty("Code").GetString(), coverage.Error!.Code);
                var error = coverage.Error.Declaration!;
                var message = row.GetProperty("Exception").GetProperty("Message").GetString()!
                    .Replace("module/", "module.propulsion/", StringComparison.Ordinal);
                Assert.Equal(message, error.Detail); Assert.Equal(EveDeclarativeFailure.Source, error.Category);
                Assert.Equal((attribute is 4 or 37 or 552 ? "ship/" : "module.propulsion/") + attribute, error.Path);
                Assert.Null(error.ModifierIndex); PropulsionReference.Sources(fixture, error.Source!);
            }
            fixture.Complete();
        }
    }

    [Fact]
    public void Original_natural_and_wrong_family_observations_keep_prior_admission_and_dispatch_boundaries()
    {
        using var corpus = PropulsionFormulaTests.Corpus();
        var rows = corpus.RootElement.GetProperty("Cases").EnumerateArray()
            .Where(r => r.GetProperty("Label").GetString() is "natural" or "wrong-category" or "wrong-group"
                or "wrong-effect").ToArray();
        Assert.Equal(8, rows.Length);
        foreach (var row in rows)
        {
            var type = row.GetProperty("TypeId").GetInt32(); var label = row.GetProperty("Label").GetString()!;
            var files = new StaticDataFixture(); var request = PropulsionFixture.Natural(files, type);
            if (label == "wrong-category")
                PropulsionFixture.Mutate(files, "groups", 46, r => r["categoryID"] = 6);
            if (label == "wrong-group")
                PropulsionFixture.Mutate(files, "types", type, r => r["groupID"] = 25);
            if (label == "wrong-effect")
                PropulsionFixture.Mutate(files, "typeDogma", type, r =>
                {
                    var effects = r["dogmaEffects"]!.AsArray();
                    var propulsion = effects.Single(e =>
                        e!["effectID"]!.GetValue<int>() == (type == 439 ? 6731 : 6730));
                    propulsion!["effectID"] = 1851;
                });
            using var fixture = new PropulsionFixture($"family-{type}-{label}", files, request);
            fixture.Write("original-helper-control.json", row);
            Assert.Null(fixture.Admission.Error);
            if (label is "wrong-category" or "wrong-group")
            {
                Assert.Null(fixture.Instances!.Plan);
                Assert.Equal(EveFitInstanceFailure.Reference, fixture.Instances.Error!.Category);
                Assert.Equal("/items/4/typeId", fixture.Instances.Error.Path);
                fixture.Complete();
                continue;
            }
            var expected = PropulsionReference.Run(fixture);
            var actual = PropulsionReference.Application(fixture, expected);
            if (label == "wrong-effect")
            {
                var first = Assert.Single(expected.Analysis!.Errors);
                Assert.Equal("MODULE_ACTIVE_NOT_APPLICABLE", first.Code);
                Assert.Equal(first.Code, actual.Error!.Code); Assert.Null(actual.Plan);
                Assert.Equal(EveOrdinaryEffectFailure.State, actual.Error.Category);
                var state = Assert.Single(actual.StateDiagnostics);
                Assert.Equal(first.Message, state.Message); Assert.Equal(first.InstanceId, state.InstanceId);
                Assert.Equal(PropulsionReference.Serialize(first.Details),
                    PropulsionReference.Serialize(state.Details));
                Assert.Same(fixture.Plan.Instances.Single(i => i.Id == "module.propulsion"), state.Module);
                PropulsionReference.Sources(fixture, Assert.IsType<EveStaticRecord>(state.Module.TypeSource));
                Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", Assert.Single(actual.Coverage,
                    c => c.SourceId == "module.propulsion" && c.EffectId == 1851).Error!.Code);
                Assert.Equal("EVE_COMPILE_COVERAGE", Assert.IsType<EngineException>(expected.CompileFailure).Code);
            }
            else Assert.NotNull(actual.Plan);
            fixture.Complete();
        }
    }

    [Theory]
    [InlineData(439, true)] [InlineData(439, false)] [InlineData(434, true)] [InlineData(434, false)]
    public void Admitted_wrong_units_keep_first_attribute_priority_and_inactive_gate(int type, bool active)
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaAttributes", 20, row => row["unitID"] = 125);
        PropulsionFixture.Mutate(files, "dogmaAttributes", 567, row => row["unitID"] = 124);
        using var fixture = new PropulsionFixture($"units-{type}-{active}", files,
            PropulsionFixture.Natural(files, type, active));
        var expected = PropulsionReference.Run(fixture);
        var actual = PropulsionReference.Application(fixture, expected);
        if (active)
        {
            Assert.Null(actual.Plan); Assert.Equal("EVE_PROPULSION_ATTRIBUTE", actual.Error!.Code);
            var coverage = actual.Coverage[actual.Error.CoverageIndex!.Value];
            Assert.Equal("module.propulsion/20", coverage.Error!.Declaration!.Path);
            Assert.Equal("Explicit valid module.propulsion/20 with unit 124 is required.",
                coverage.Error.Declaration.Detail);
        }
        else
        {
            Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
            Assert.Equal(EveOrdinaryEffectState.InactiveState,
                Assert.Single(actual.Coverage, c => c.EffectId == (type == 439 ? 6731 : 6730)).State);
        }
        fixture.Complete();
    }

    [Theory]
    [InlineData(439)] [InlineData(434)]
    public void Nonempty_declarations_keep_original_declarative_path_and_public_formula(int type)
    {
        var files = new StaticDataFixture(); var effect = type == 439 ? 6731 : 6730;
        PropulsionFixture.Mutate(files, "dogmaEffects", effect, row => row["modifierInfo"] = new JsonArray(
            EffectFixture.Modifier("shipID", "ItemModifier", 6, 20, 37)));
        using var fixture = new PropulsionFixture("nonempty-" + type, files, PropulsionFixture.Natural(files, type));
        var expected = PropulsionReference.Run(fixture);
        Assert.Null(expected.CompileFailure);
        var actual = PropulsionReference.Application(fixture, expected);
        var expansion = Assert.Single(actual.Plan!.Expansions, e => e.EffectId == effect);
        var edge = Assert.Single(expansion.Edges);
        Assert.Equal(6, edge.Operation); Assert.Null(edge.Formula);
        Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, expansion.State);
        var direct = EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, expansion.SourceId, effect);
        Assert.Null(direct.Error); Assert.Equal(expansion.Edges, direct.Expansion!.Edges);
        fixture.Complete();
    }
}
