using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.GroupReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;
using static NEngine.Integration.Tests.NativeFitting.GroupQualification.GroupQualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Groups;

public sealed class GroupHostReferenceTests
{
    public static IEnumerable<object[]> Cases => GroupCases.All.SelectMany(c =>
        new[] { new object[] { c.Id, false }, new object[] { c.Id, true } });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Host_preserves_frozen_group_projection_and_original_publication(string id, bool explain)
    {
        var c = GroupCases.All.Single(c => c.Id == id);
        var request = GroupCases.Request(c);
        using var f = new EffectFixture(GroupCases.Files(c, []), request);
        var expected = Frozen("expected", id); var control = Frozen("controls", id);
        Equal(control["AlteredInput"], request);
        Assert.Equal(control["InputSha256"]!.GetValue<string>(), f.Plan.InputSha256);
        Assert.Equal(control["SubsetSha256"]!.GetValue<string>(), f.Plan.SubsetSha256);
        Equal(expected, GroupCapture.Observe(f, request, out var full));
        Assert.NotNull(JsonNode.Parse(full));
        var service = new EveNativeStaticService(f.Data);
        StaticAttributeQuery[] users = [new("ship", 101), new("ship", 102)];
        var bytes = InstanceFixture.Bytes(request);
        var replay = explain ? service.ExplainOrdinaryInitialEvaluation(bytes, users) : null;
        var value = explain ? null : service.EvaluateOrdinary(bytes, users);
        var instances = replay?.InstanceAdmission ?? value!.InstanceAdmission;
        var app = replay?.Application ?? value!.Application!;
        var state = replay?.State ?? value!.State;
        if (c.InvalidActive)
        {
            Assert.Equal(EveNativeStaticState.ApplicationRejected, state);
            Assert.False(app.Succeeded); Assert.Null(app.Plan);
            Assert.Null(replay?.QualificationPlanning ?? value?.QualificationPlanning);
            Assert.Null(replay?.GraphAdmission ?? value?.GraphAdmission);
            Assert.Null(replay?.Qualification ?? value?.Qualification);
            Assert.Null(replay?.Explanation); Assert.Null(value?.Evaluation);
            Assert.Equal(EveOrdinaryEffectFailure.State, app.Error!.Category);
            var errors = expected["Analysis"]!["Errors"]!.AsArray();
            Assert.Equal(new[] { "MODULE_ACTIVE_NOT_APPLICABLE", "ACTIVE_GROUP_LIMIT" },
                errors.Select(e => e!["Code"]!.GetValue<string>()));
            Equal(new JsonArray(errors.Where(e => e!["Code"]!.GetValue<string>() ==
                "MODULE_ACTIVE_NOT_APPLICABLE").Select(e => e!.DeepClone()).ToArray()),
                Serialize(app.StateDiagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details })));
            StateAssertions.Origins(instances.Plan!, app.StateDiagnostics);
            Assert.Equal(app.StateDiagnostics[0].Code, app.Error.Code);
            Assert.Equal($"instances[{app.StateDiagnostics[0].InstanceIndex}]/state", app.Error.Path);
            Assert.Null(app.Error.CoverageIndex);
            OrdinaryAssertions.Pending(instances.Plan!);
            return;
        }
        var planning = replay?.QualificationPlanning ?? value!.QualificationPlanning!;
        var query = (replay?.GraphAdmission ?? value!.GraphAdmission)!.Query!;
        var result = replay?.Qualification ?? value!.Qualification!;
        var evaluation = replay?.Explanation?.Evaluation ?? value!.Evaluation!;
        var plan = planning.Plan!;
        OrdinaryAssertions.Identity(instances, app, query);
        WeaponTailHostOwnership.Check(app, planning, result, query, evaluation);
        GroupHostAssertions.Plan(plan, expected["Sources"]!,
            WeaponTailHostLayout.Tail(request, plan.InstancePlan).Select(t => t.Key)
                .Concat(["pilot/352", "ship/283", "ship/1271", "pilot/458", "ship/283", "ship/1271"]).ToArray());
        WeaponTailHostLayout.Plan(plan, replay?.ChargeValidation ?? value!.ChargeValidation!, request);
        WeaponTailHostOutcome.Group(expected, result, JsonNode.Parse(full)!["Analysis"]!);
        NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification.FinalWeaponAssertions
            .Sources(result, query, JsonNode.Parse(full)!["Analysis"], replay?.Explanation);
        Assert.Same(plan.GroupPlan, result.Plan.GroupPlan);
        var permits = id is "rifter-original" or "caracal-original" or "group-exact" or "offline-excluded"
            or "inactive-excluded" or "zero-unlimited" or "launcher-group-exact";
        Assert.Equal(permits, result.PermitsUserReads);
        Assert.Equal(permits ? EveNativeStaticState.Evaluated : EveNativeStaticState.QualificationRejected, state);
        Assert.Equal(permits ? EveNativeQualificationStatus.Completed : EveNativeQualificationStatus.BlockedByConsumer,
            evaluation.Qualification!.Status);
        Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (permits)
        {
            Assert.Equal(new[] { 0, 1 }, evaluation.CompletedRootIndices);
            foreach (var read in evaluation.Results)
            {
                var trace = expected["Sources"]!["TracesInRuleOrder"]!.AsArray().Single(t =>
                    t!["Key"]!.GetValue<string>() == read.Query.ItemId + "/" + read.Query.AttributeId)!;
                Assert.Equal(trace["Value"]!.GetValue<string>(), read.ValueBits!.Value.ToString("x16"));
            }
        }
        else
        {
            Assert.Empty(evaluation.CompletedRootIndices);
            Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
            if (replay is not null) Assert.Empty(replay.Explanation!.Reads);
        }
        if (replay is not null) OrdinaryAssertions.Explanation(replay.Explanation!);
    }
}
