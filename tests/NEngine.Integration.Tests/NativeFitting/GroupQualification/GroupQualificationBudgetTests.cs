using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.GroupQualification;

public sealed class GroupQualificationBudgetTests
{
    [Fact]
    public void Ordinary_rules_do_not_use_256_user_budget_or_change_indices_and_duplicate_rejection()
    {
        var c = CalibrationCases.All[0]; var files = CalibrationCases.Files(c, []);
        NativeGraphFixture.Definitions(files, rows =>
        {
            for (var i = 0; i < 257; i++)
            {
                var definition = InstanceFixture.Attribute(910000 + i);
                definition["defaultValue"] = 1.0; rows.Add(definition);
            }
        });
        using var f = new EffectFixture(files, CalibrationCases.Request(c));
        var plan = GroupQualificationFixture.Plan(f);
        var users = Enumerable.Range(910000, 256).Select(id => new StaticAttributeQuery("ship", id, true)).ToArray();
        var query = Query(plan, users); var session = query.BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.True(result.PermitsUserReads);
        var explanation = session.CompleteUserExplanation(result.PermitsUserReads);
        Assert.Equal(Enumerable.Range(0, 256), explanation.Evaluation.CompletedRootIndices);
        Assert.Equal(Enumerable.Range(0, 256), explanation.Reads.Select(r => r.RequestIndex));
        Assert.Equal(Enumerable.Range(0, 256), explanation.Reads.Select(r => r.RootOrdinal));
        var old = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
            plan.Application.Plan!.Expansions, users).Query!;
        ServiceAssertions.Evaluation(old.Evaluate(), explanation.Evaluation);
        var rejected = EveNativeGraphAdmission.CompileExpandedQualified(f.Plan, f.Data,
            plan.Application.Plan.Expansions, [.. users, new("ship", 910256, true)], plan.RootPlan);
        Assert.Null(rejected.Query); Assert.Equal(EveNativeGraphFailure.Budget, rejected.Error!.Category);
        rejected = EveNativeGraphAdmission.CompileExpandedQualified(f.Plan, f.Data,
            plan.Application.Plan.Expansions, [users[0], users[0]], plan.RootPlan);
        Assert.Equal(EveNativeGraphFailure.Queries, rejected.Error!.Category);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Business_qualification_cache_does_not_warm_user_depth_admission(bool userWarm)
    {
        var c = CalibrationCases.All[0]; var files = CalibrationCases.Files(c, []);
        NativeGraphFixture.Definitions(files, rows =>
        {
            for (var i = 0; i < 129; i++)
            {
                var definition = InstanceFixture.Attribute(920000 + i);
                definition["defaultValue"] = 1.0;
                if (i != 128) definition["minAttributeID"] = 920001 + i;
                rows.Add(definition);
            }
            rows.Single(r => r["_key"]!.GetValue<int>() == 101)["minAttributeID"] = 920128;
        });
        using var f = new EffectFixture(files, CalibrationCases.Request(c));
        var plan = GroupQualificationFixture.Plan(f);
        StaticAttributeQuery[] users = userWarm
            ? [new("bad", 49), new("ship", 920128, true), new("ship", 920000, true)]
            : [new("bad", 49), new("ship", 920000, true), new("ship", 920128, true)];
        var q = Query(plan, users); var session = q.BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.True(result.PermitsUserReads);
        var actual = session.CompleteUserExplanation(result.PermitsUserReads);
        var old = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
            plan.Application.Plan!.Expansions, users).Query!;
        Assert.Equal(old.GraphSha256, q.GraphSha256);
        ServiceAssertions.Evaluation(old.Evaluate(), actual.Evaluation);
        Assert.Equal(userWarm ? -1 : 1, actual.Evaluation.UnsupportedQueryIndex);
        Assert.Equal(userWarm ? 2 : 0, actual.Reads.Count);
        Assert.Contains(actual.Slots, slot => slot.Key.Item == "ship" && slot.Key.Attribute == 920128);
        Assert.Equal(userWarm ? StaticQueryStatus.Success : StaticQueryStatus.UnsupportedQueryDepth,
            actual.Evaluation.Results[1].Status);
    }
}
