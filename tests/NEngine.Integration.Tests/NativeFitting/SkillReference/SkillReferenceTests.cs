using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillReference;

public sealed class SkillReferenceTests
{
    public static IEnumerable<object[]> Cases => SkillCases.All.Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Complete_public_analysis_compile_and_original_plan_sources_match_frozen_returns(string id)
    {
        var expected = SkillJson.Read(id + ".json");
        var files = new StaticDataFixture();
        var request = SkillCases.Request(id);
        var data = files.Compile();
        Assert.True(data.Succeeded); Assert.Null(data.Error); Assert.NotNull(data.Data);
        var instance = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
        Assert.True(instance.Succeeded); Assert.Null(instance.Error); Assert.NotNull(instance.Plan);
        var plan = instance.Plan;
        SkillJson.Equal(expected["Admission"], Node(new
        {
            T113Succeeded = data.Succeeded, T113Failure = data.Error, T114Succeeded = instance.Succeeded,
            T114Failure = instance.Error, PlanPresent = instance.Plan is not null,
        }));
        SkillJson.Equal(expected["Control"], Node(ChargeCapture.Control(new(id), files, request, [],
            data.Error, instance.Error, plan)));
        SkillJson.Equal(expected["Sources"], Node(SkillSources.Project(plan)));
        SkillSourceAssertions.Verify(plan, files, request);
        using var fixture = new EffectFixture(files, request);
        var actual = SkillCapture.Observe(fixture, request);
        SkillJson.Equal(expected["Actual"], actual);
        Assert.Null(actual["AnalyzeFailure"]);
        Assert.True(actual["Analysis"]!["StaticCoverageComplete"]!.GetValue<bool>());
        Assert.Empty(actual["Analysis"]!["Warnings"]!.AsArray());
        // Compare the existing six-field plan to the independently observed full public issues.
        var projected = plan.Diagnostics.Select(d => new
        {
            Code = "SKILL_REQUIRED", Message = $"{d.InstanceId} requires {d.SkillTypeId} level {d.RequiredLevel}.",
            d.InstanceId, Details = new
            {
                FieldPath = d.Path, TypeId = plan.Instances.Single(i => i.Id == d.InstanceId).TypeId,
                d.InstanceId, ResourceId = "skill_level", Used = (double)d.ActualLevel,
                Limit = (double)d.RequiredLevel, d.SkillTypeId,
                Dependencies = new[] { d.InstanceId, "skill." + d.SkillTypeId },
            },
        });
        SkillJson.Equal(actual["Analysis"]!["Errors"], Node(projected));
        // A separate public Compile call observes its own return/exception; Analyze never grants admission.
        SkillJson.Equal(expected["Compile"], SkillCapture.Compile(fixture, request));
        foreach (var pending in new[] { plan.Effects, plan.ChargeCompatibility, plan.ActivationApplicability,
            plan.Installation, plan.Resources }) Assert.Equal(EveFitPendingStatus.Pending, pending);
    }

    [Fact]
    public void Original_input_manifest_subset_all_files_and_loaded_raw_core_have_independent_identities()
        => SkillJson.Equal(SkillJson.Read("identity.json"), Node(SkillCapture.Identity()));

    [Theory]
    [InlineData("omitted", 0, "omitted_skill_policy_untrained")]
    [InlineData("zero", 0, "pilot_skill_level")]
    [InlineData("trained-low", 1, "pilot_skill_level")]
    [InlineData("zero-low", 0, "pilot_skill_level")]
    [InlineData("trained-first", 1, "pilot_skill_level")]
    [InlineData("original", 5, "pilot_skill_level")]
    public void Controls_only_change_authorized_skills_and_preserve_distinct_level_origins(
        string id, int level, string origin)
    {
        var original = JsonNode.Parse(SkillCases.OriginalBytes)!.AsObject();
        var request = SkillCases.Request(id);
        var skills = request["skills"]!.DeepClone().AsObject();
        request.Remove("skills"); original.Remove("skills");
        SkillJson.Equal(original, request);
        var originalSkills = JsonNode.Parse(SkillCases.OriginalBytes)!["skills"]!.AsObject();
        Assert.Equal(id == "omitted" ? 6 : 7, skills.Count);
        foreach (var p in originalSkills.Where(p => p.Key is not ("3318" or "3300")))
            SkillJson.Equal(p.Value, skills[p.Key]);
        Assert.Equal(id is "trained-low" or "zero-low" or "trained-first" ? 1 : 5,
            skills["3300"]!.GetValue<int>());
        if (id == "omitted") Assert.False(skills.ContainsKey("3318"));
        else Assert.Equal(level, skills["3318"]!.GetValue<int>());
        var order = originalSkills.Select(p => p.Key).Where(k => k != "3318").ToList();
        if (id == "trained-first") order.Insert(0, "3318");
        else if (id != "omitted") order.Add("3318");
        Assert.Equal(order, skills.Select(p => p.Key));
        var plan = new InstanceFixture().Plan(InstanceFixture.Bytes(SkillCases.Request(id)));
        var skill = plan.Instances.Single(i => i.Id == "skill.3318");
        Assert.Equal(BitConverter.DoubleToInt64Bits(level),
            BitConverter.DoubleToInt64Bits(skill.Attributes[280].Value));
        Assert.Equal(origin, skill.Attributes[280].Origin);
        if (level == 0) Assert.DoesNotContain(plan.Diagnostics, d => d.InstanceId == "skill.3318");
        Assert.Contains(plan.Instances, i => i.Id == "skill.3300");
    }

    internal static JsonNode Node(object value) => JsonSerializer.SerializeToNode(value, SkillCapture.Options)!;
}
