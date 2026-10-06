using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

public sealed class NullifierAttributeTests
{
    internal const string Message = "Explicit bounded duration, delay, cost and unit immunity bonus required.";
    private const string Typed = "Explicit typed group/type fitting restrictions required.";
    private const string Hull = "Hull does not match the official nullifier group or type restriction.";

    public static IEnumerable<object[]> Attributes()
    {
        foreach (var id in new[] { 6, 3115, 669, 3120 })
            foreach (var kind in new[] { "unit", "missing", "value" })
                foreach (var active in new[] { false, true }) yield return [id, kind, active];
    }

    [Theory]
    [MemberData(nameof(Attributes))]
    public void Explicit_unit_and_value_gates_remain_preinactive(int id, string kind, bool active)
        => new NullifierFixture(active: active).Check(f =>
        {
            if (kind == "unit") f.Edit("dogmaAttributes", id, r => r["unitID"] = 1);
            else f.Edit("typeDogma", f.Type, r =>
            {
                var value = Attribute(r, id);
                if (kind == "missing") r["dogmaAttributes"]!.AsArray().Remove(value);
                else value["value"] = id == 6 ? -1d : 0d;
            });
            NullifierSourceReference.Failure(f, "NULLIFIER_ATTRIBUTE", Message, "module.nullifier/" + id);
            var declaration = Assert.Single(f.Actual!.Coverage,
                c => c.SourceId == "module.nullifier" && c.EffectId == 8117).Error!.Declaration!;
            Assert.Equal(kind == "unit" ? EveStaticTable.DogmaAttributes : EveStaticTable.TypeDogma,
                declaration.Source!.Table);
            Assert.Equal(kind == "unit" ? id : f.Type, declaration.Source.Id);
        });

    [Theory]
    [InlineData(6, -1d)] [InlineData(3115, -1d)] [InlineData(669, -1d)]
    [InlineData(3120, -1d)] [InlineData(3120, 2d)]
    public void Negative_values_and_nonunit_immunity_are_exact_source_failures(int id, double value)
        => new NullifierFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => Attribute(r, id)["value"] = value);
            NullifierSourceReference.Failure(f, "NULLIFIER_ATTRIBUTE", Message, "module.nullifier/" + id);
        });

    [Theory]
    [InlineData(6)] [InlineData(3115)] [InlineData(669)] [InlineData(3120)]
    public void Four_attribute_checks_preserve_order_before_hull_checks(int first)
        => new NullifierFixture(active: false).Check(f =>
        {
            var ids = new[] { 6, 3115, 669, 3120 };
            f.Edit("typeDogma", f.Type, r =>
            {
                foreach (var id in ids.Skip(Array.IndexOf(ids, first))) Attribute(r, id)["value"] = -1d;
                foreach (var id in Restrictions(f)) Attribute(r, id)["value"] = -1d;
            });
            NullifierSourceReference.Failure(f, "NULLIFIER_ATTRIBUTE", Message, "module.nullifier/" + first);
        });

    [Theory]
    [InlineData(0d)] [InlineData(-1d)] [InlineData(1.5d)] [InlineData(2147483648d)]
    public void Hull_restrictions_remain_positive_integral_and_bounded(double value)
        => new NullifierFixture(active: false).Check(f =>
        {
            var id = Restrictions(f)[0];
            f.Edit("typeDogma", f.Type, r => Attribute(r, id)["value"] = value);
            NullifierSourceReference.Failure(f, "NULLIFIER_HULL", Typed, "module.nullifier/" + id, true);
            Assert.Same(f.Plan.Definitions.Single(d => d.Record.Id == id).Record,
                f.Actual!.Error!.Declaration!.Source);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Hull_unit_validation_and_no_matching_hull_are_distinct(bool badUnit)
        => new NullifierFixture(active: false).Check(f =>
        {
            var ids = Restrictions(f); var id = ids[0];
            if (badUnit) f.Edit("dogmaAttributes", id, r => r["unitID"] = 1);
            else f.Edit("typeDogma", f.Type, r =>
            {
                foreach (var restriction in ids) Attribute(r, restriction)["value"] = 1d;
            });
            NullifierSourceReference.Failure(f, "NULLIFIER_HULL", badUnit ? Typed : Hull,
                badUnit ? "module.nullifier/" + id : "module.nullifier", true);
        });

    [Fact]
    public void Valid_earlier_hull_match_does_not_skip_later_invalid_restriction()
        => new NullifierFixture(active: false).Check(f =>
        {
            var ids = Restrictions(f); Assert.True(ids.Length >= 2);
            f.Edit("typeDogma", f.Type, r => Attribute(r, ids[^1])["value"] = 0d);
            NullifierSourceReference.Failure(f, "NULLIFIER_HULL", Typed, "module.nullifier/" + ids[^1], true);
        });

    [Theory]
    [InlineData(58919, false)] [InlineData(58919, true)] [InlineData(58972, false)] [InlineData(58972, true)]
    public void Wrong_actual_hull_is_rejected_before_active_or_inactive_projection(int type, bool active)
        => new NullifierFixture(type, active, ship: 587).Check(f =>
        {
            NullifierSourceReference.Failure(f, "NULLIFIER_HULL", Hull, "module.nullifier", true);
        });

    [Theory]
    [InlineData(6, 1000000001d)] [InlineData(3115, 0.5d)] [InlineData(669, 0.5d)]
    [InlineData(669, 4000000d)]
    public void SourceValidate_does_not_invent_later_public_Project_bounds(int id, double value)
        => new NullifierFixture(active: false).Check(f =>
        {
            f.Edit("typeDogma", f.Type, r => Attribute(r, id)["value"] = value); f.Admit();
            var graph = NullifierSourceReference.Graph(f);
            EveNullifier.Validate(graph, graph.Items[1], NullifierSourceReference.Row(f, "dogmaEffects", 8117), true);
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); NullifierComparisons.NullifierEdges(f, actual.Plan!, false);
            var store = f.Store();
            var request = Wire.Parse<EveFitRequest>(System.Text.Encoding.UTF8.GetString(f.Input));
            foreach (var compile in new[] { false, true })
            {
                var error = Assert.Throws<EngineException>(() =>
                {
                    var engine = new EveFitting(store, useAnalysisCache: false);
                    if (compile) engine.Compile(request); else engine.Analyze(request);
                });
                Assert.Equal("NULLIFIER_ATTRIBUTE", error.Code);
                Assert.Equal("Bounded duration, delay and cost required.", error.Message);
                Assert.Null(error.Details); Assert.Null(error.Issues);
            }
        });

    [Fact]
    public void Other_data_identity_cannot_supply_a_trusted_plan()
        => new NullifierFixture().Check(f =>
        {
            f.Admit(); var other = new NullifierFixture();
            other.Edit("typeDogma", other.Type, r => Attribute(r, 6)["value"] = 1d); other.Admit();
            var result = EveOrdinaryEffectApplication.Compile(f.Plan, other.Data); f.Actual = result;
            Assert.Null(result.Plan); Assert.Equal("DATA_BINDING", result.Error!.Code);
            Assert.Empty(result.Coverage); Assert.Empty(result.SemanticBindings);
        });

    internal static JsonNode Attribute(JsonObject row, int id)
        => Assert.Single(row["dogmaAttributes"]!.AsArray(), a => a!["attributeID"]!.GetValue<int>() == id)!;

    private static int[] Restrictions(NullifierFixture f)
        => NullifierSourceReference.Row(f, "typeDogma", f.Type).GetProperty("dogmaAttributes").EnumerateArray()
            .Select(a => a.GetProperty("attributeID").GetInt32()).Where(id =>
            {
                var name = NullifierSourceReference.Row(f, "dogmaAttributes", id).GetProperty("name").GetString()!;
                return name.StartsWith("canFitShipGroup", StringComparison.Ordinal)
                    || name.StartsWith("canFitShipType", StringComparison.Ordinal);
            }).ToArray();
}
