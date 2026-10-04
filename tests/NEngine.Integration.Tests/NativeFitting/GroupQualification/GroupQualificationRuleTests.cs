using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.GroupReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;
using static NEngine.Integration.Tests.NativeFitting.GroupQualification.GroupQualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.GroupQualification;

public sealed class GroupQualificationRuleTests
{
    [Theory]
    [InlineData(5.0, 2.5, 4.0)] [InlineData(0.0, -1.0, 2.5)]
    [InlineData(-0.0, -1.0, 0.0)] [InlineData(4.0, 3.0, 5.0)]
    public void Heterogeneous_members_read_every_final_value_and_use_positive_minimum(double a, double b, double c)
    {
        var control = new GroupCase("heterogeneous", ActiveCount: 3);
        var files = GroupCases.Files(control, []);
        Clone(files, "types"); Clone(files, "typeDogma");
        var request = GroupCases.Request(control);
        request["items"]![1]!["typeId"] = 9484; request["items"]![2]!["typeId"] = 9485;
        foreach (var (type, value) in new[] { (484, a), (9484, b), (9485, c) })
            foreach (var attribute in new[] { 1544, 978, 763 }) Value(files, type, attribute, value);
        using var f = new EffectFixture(files, request);
        var result = RunReference(f, request);
        Assert.Equal(new[] { 484, 9484, 9485 }, result.Plan.GroupPlan!.Groups[0].Ranges[0].Members
            .Select(m => m.Module.TypeId));
        foreach (var attribute in new[] { 1544, 978, 763 })
        {
            var reads = result.Reads.Where(r => r.Key.Attribute == attribute && r.Source.Item.GroupId == 55);
            Assert.Equal(new[] { a, b, c }.Select(v => (long?)BitConverter.DoubleToInt64Bits(v)),
                reads.Select(r => r.ValueBits));
        }
    }

    [Theory]
    [InlineData(-1.0)] [InlineData(-0.0)] [InlineData(2.5)] [InlineData(3.0)]
    public void Hardpoints_keep_raw_capacity_without_extra_unit_rounding_or_warning_rules(double capacity)
    {
        var c = new GroupCase("hardpoint-double", Hardpoints: capacity, OfflineLast: true);
        var files = GroupCases.Files(c, []);
        Change(files, "dogmaAttributes", 102, row => row["unitID"] = 106);
        using var f = new EffectFixture(files, GroupCases.Request(c));
        var result = RunReference(f, GroupCases.Request(c));
        Assert.DoesNotContain(result.Warnings, w => w.Details!.ResourceId == "turretHardpoints");
    }

    [Fact]
    public void Group_limits_use_modified_graph_values_and_rules_do_not_suppress_resource_warnings()
    {
        var c = new GroupCase("final-value", Quantity: 8, Online: 8, ActiveLimit: 8, ActiveCount: 3,
            Hardpoints: 2, BothMarkers: true);
        var files = GroupCases.Files(c, []);
        // Existing declarative gyro effect: append a supported location/group assignment, not an adapter.
        Change(files, "dogmaEffects", 89, row => row["modifierInfo"]!.AsArray().Add(
            EffectFixture.Modifier(function: "LocationGroupModifier", operation: 7, from: 547,
                target: 1544, group: 55)));
        Value(files, 520, 547, 1.5); Value(files, 587, 48, 1); Value(files, 587, 11, 1);
        using var f = new EffectFixture(files, GroupCases.Request(c));
        var result = RunReference(f, GroupCases.Request(c));
        Assert.Contains(result.Diagnostics, d => d.Code == "QUANTITY_LIMIT");
        Assert.Equal(2, result.Warnings.Count);
        Assert.All(result.Reads.Where(r => r.Key.Attribute == 1544 && r.Source.Item.GroupId == 55), r =>
        { Assert.Equal(1.5, r.Value); Assert.NotEmpty(r.Source.Modifiers); });
    }

    private static EveOrdinaryQualificationResult RunReference(EffectFixture f, JsonObject request)
    {
        var observed = GroupCapture.Observe(f, request, out var full);
        var output = Path.Combine(StaticDataFixture.Root, ".tools/T141-local-reference", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "input.json"), request.ToJsonString());
        File.WriteAllBytes(Path.Combine(output, "manifest.json"), f.Files.ManifestBytes);
        File.WriteAllText(Path.Combine(output, "full-analysis.json"), full);
        File.WriteAllText(Path.Combine(output, "actual.json"), observed.ToJsonString());
        GroupLocalEvidence.Write(f, output);
        var plan = GroupQualificationFixture.Plan(f); var query = Query(plan);
        var session = query.BeginQualifiedEvaluation(); var replay = query.BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        var explained = EveOrdinaryQualification.Consume(plan, replay);
        Compare(observed, result); Compare(observed, explained);
        Assert.Equal(result.Reads, explained.Reads);
        session.CompleteUserEvaluation(result.PermitsUserReads);
        replay.CompleteUserExplanation(explained.PermitsUserReads);
        return result;
    }

    private static void Clone(StaticDataFixture files, string table)
    {
        var path = StaticDataFixture.MainPath(table);
        var rows = StaticDataFixture.Lines(files.Content[path]).Select(s => JsonNode.Parse(s)!.AsObject()).ToList();
        var original = rows.Single(r => r["_key"]!.GetValue<int>() == 484);
        foreach (var id in new[] { 9484, 9485 })
        { var row = original.DeepClone().AsObject(); row["_key"] = id; rows.Add(row); }
        InstanceFixture.Rows(files, table, rows.ToArray());
    }
}
