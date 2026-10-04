using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.OrdinaryQualification;

public sealed class QualificationRuleTests
{
    [Theory]
    [InlineData(2.0)] [InlineData(2.5)] [InlineData(3.0)] [InlineData(-1.0)]
    public void Capacity_uses_final_double_without_rounding_positive_or_unit_restrictions(double capacity)
    {
        var c = CalibrationCases.All[0];
        var files = CalibrationCases.Files(c, []);
        Value(files, 587, 14, capacity);
        Change(files, "dogmaAttributes", 14, row => row["unitID"] = 106);
        using var f = new EffectFixture(files, CalibrationCases.Request(c));
        Compare(f, CalibrationCases.Request(c));
    }

    [Theory]
    [InlineData(31680)] [InlineData(34268)]
    public void Rig_size_resolves_unique_name_from_binding_instead_of_frozen_id(int type)
    {
        var c = new CalibrationCase("renamed-rigSize", Rigs: [type]);
        var files = CalibrationCases.Files(c, []);
        Change(files, "dogmaAttributes", 1547, row => { row["_key"] = 901547; row["unitID"] = 106; });
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (Path.GetFileNameWithoutExtension(path) != "typeDogma") continue;
            var rows = StaticDataFixture.Lines(files.Content[path]).Select(l => JsonNode.Parse(l)!.AsObject());
            var output = new List<string>();
            foreach (var row in rows)
            {
                foreach (var value in row["dogmaAttributes"]!.AsArray())
                    if (value!["attributeID"]!.GetValue<int>() == 1547) value["attributeID"] = 901547;
                output.Add(row.ToJsonString());
            }
            files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', output) + "\n");
        }
        var request = CalibrationCases.Request(c);
        using var f = new EffectFixture(files, request);
        var result = Compare(f, request);
        Assert.Contains(result.Plan.RootPlan.Roots, r => r.AttributeId == 901547);
        Assert.DoesNotContain(result.Plan.RootPlan.Roots, r => r.AttributeId == 1547);
        if (type == 34268)
            Assert.Equal(new[] { "ship/901547", "module.rigZ/901547" },
                Assert.Single(result.Diagnostics).Details!.Dependencies);
    }

    [Fact]
    public void All_slot_errors_are_collected_and_resource_warnings_still_follow()
    {
        var c = new CalibrationCase("multi-error", Rigs: [34268, 34268], Capacity: 1, Cpu: 200, Pg: 200);
        var files = CalibrationCases.Files(c, []);
        Value(files, 587, 14, 0); Value(files, 587, 1137, 0);
        var request = CalibrationCases.Request(c);
        using var f = new EffectFixture(files, request);
        var result = Compare(f, request);
        Assert.True(result.Diagnostics.Count >= 7); Assert.Equal(3, result.Warnings.Count);
        Assert.Equal(result.Plan.RootPlan.Roots.Count, result.Reads.Count);
        Assert.False(result.PermitsUserReads); Assert.True(result.IsComplete);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_or_nonunique_rig_size_name_is_a_cold_planning_failure(bool duplicate)
    {
        var c = new CalibrationCase("rigSize-definition", Rigs: [31680]);
        var files = CalibrationCases.Files(c, []);
        Change(files, "dogmaAttributes", duplicate ? 1153 : 1547,
            row => row["name"] = duplicate ? "rigSize" : "renamedSize");
        using var f = new EffectFixture(files, CalibrationCases.Request(c));
        var application = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        Assert.True(application.Succeeded);
        var planned = EveOrdinaryQualificationPlanning.Create(application);
        Assert.Null(planned.Plan);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.RigSizeDefinition, planned.Error!.Category);
    }

    private static EveOrdinaryQualificationResult Compare(EffectFixture f, JsonObject request)
    {
        var expected = CalibrationCapture.Observe(f, request, out _);
        Assert.Null(expected["AnalyzeFailure"]);
        var plan = Plan(f); var q = Query(plan);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        var replay = EveOrdinaryQualification.Consume(plan, e);
        Assert.True(result.IsComplete); Assert.Null(result.Failure);
        Equal(Serialize(result.Diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details })),
            Serialize(replay.Diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details })));
        Equal(Serialize(result.Resources.Select(r => new { r.Id, r.Unit, r.Used, r.Capacity,
            r.Remaining, r.WithinCapacity })), Serialize(replay.Resources.Select(r =>
            new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })));
        var errors = expected["Analysis"]!["Errors"]!.AsArray().Where(x =>
            x!["Code"]!.GetValue<string>() is "SLOT_UNAVAILABLE" or "RIG_SIZE");
        Equal(new JsonArray(errors.Select(x => x!.DeepClone()).ToArray()),
            Serialize(result.Diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details })));
        var resources = expected["Analysis"]!["Resources"]!.AsArray().Take(3);
        Equal(new JsonArray(resources.Select(x => x!.DeepClone()).ToArray()), Serialize(result.Resources.Select(r =>
            new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })));
        Equal(expected["Analysis"]!["Warnings"], Serialize(result.Warnings.Select(w =>
            new { w.Code, w.Message, w.InstanceId, w.Details })));
        foreach (var diagnostic in result.Diagnostics)
        {
            Assert.Contains(diagnostic.Origin, plan.Slots);
            foreach (var source in diagnostic.Sources) Assert.Same(s.Reads[source.ReadIndex], source);
        }
        s.CompleteUserEvaluation(result.PermitsUserReads); e.CompleteUserExplanation(replay.PermitsUserReads);
        return result;
    }
}
