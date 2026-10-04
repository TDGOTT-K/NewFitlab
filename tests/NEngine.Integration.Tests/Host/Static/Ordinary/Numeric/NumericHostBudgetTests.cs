using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;

public sealed class NumericHostBudgetTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Qualification_does_not_spend_user_budget_or_shift_indices(bool explain)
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
        var service = new EveNativeStaticService(f.Data);
        var bytes = InstanceFixture.Bytes(CalibrationCases.Request(c));
        var users = Enumerable.Range(910000, 256).Select(id => new StaticAttributeQuery("ship", id, true)).ToArray();
        var replay = explain ? service.ExplainOrdinaryInitialEvaluation(bytes, users) : null;
        var value = explain ? null : service.EvaluateOrdinary(bytes, users);
        var result = replay?.Qualification ?? value!.Qualification!;
        var query = (replay?.GraphAdmission ?? value!.GraphAdmission)!.Query!;
        var evaluation = replay?.Explanation?.Evaluation ?? value!.Evaluation!;
        Assert.True(result.PermitsUserReads);
        Assert.Equal(Enumerable.Range(0, 256), evaluation.CompletedRootIndices);
        Assert.Equal(Enumerable.Range(0, 256), evaluation.Results.Select(r => r.RequestIndex));
        if (replay is not null)
        {
            Assert.Equal(Enumerable.Range(0, 256), replay.Explanation!.Reads.Select(r => r.RequestIndex));
            Assert.Equal(Enumerable.Range(0, 256), replay.Explanation.Reads.Select(r => r.RootOrdinal));
        }
        var old = EveNativeGraphAdmission.CompileExpanded(query.InstancePlan, f.Data, query.Expansions, users).Query!;
        ServiceAssertions.Evaluation(old.Evaluate(), evaluation);
        foreach (var tooMany in new[] { true, false })
        {
            StaticAttributeQuery[] invalid = tooMany ? [.. users, new("ship", 910256, true)] : [users[0], users[0]];
            var rejected = service.EvaluateOrdinary(bytes, invalid);
            var rejectedReplay = service.ExplainOrdinaryInitialEvaluation(bytes, invalid);
            Assert.Equal(EveNativeStaticState.GraphRejected, rejected.State);
            Assert.Equal(rejected.State, rejectedReplay.State);
            Assert.Equal(tooMany ? EveNativeGraphFailure.Budget : EveNativeGraphFailure.Queries,
                rejected.GraphAdmission!.Error!.Category);
            Assert.Equal(rejected.GraphAdmission.Error, rejectedReplay.GraphAdmission!.Error);
            Assert.True(rejected.QualificationPlanning!.Succeeded);
            Assert.Null(rejected.Qualification); Assert.Null(rejected.Evaluation);
            Assert.Null(rejectedReplay.Qualification); Assert.Null(rejectedReplay.Explanation);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Qualification_cache_cannot_warm_user_129_chain(bool userWarm)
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
            rows.Single(r => r["_key"]!.GetValue<int>() == 14)["minAttributeID"] = 920128;
        });
        using var f = new EffectFixture(files, CalibrationCases.Request(c));
        var service = new EveNativeStaticService(f.Data);
        var bytes = InstanceFixture.Bytes(CalibrationCases.Request(c));
        StaticAttributeQuery[] users = userWarm
            ? [new("bad", 49), new("ship", 920128, true), new("ship", 920000, true)]
            : [new("bad", 49), new("ship", 920000, true), new("ship", 920128, true)];
        var replay = service.ExplainOrdinaryInitialEvaluation(bytes, users);
        var value = service.EvaluateOrdinary(bytes, users);
        Assert.Equal(EveNativeStaticState.Evaluated, replay.State); Assert.Equal(replay.State, value.State);
        var query = replay.GraphAdmission!.Query!;
        var old = EveNativeGraphAdmission.CompileExpanded(query.InstancePlan, f.Data, query.Expansions, users).Query!;
        Assert.Equal(old.GraphSha256, query.GraphSha256);
        ServiceAssertions.Evaluation(old.Evaluate(), replay.Explanation!.Evaluation);
        ServiceAssertions.Evaluation(value.Evaluation!, replay.Explanation.Evaluation);
        Assert.Equal(userWarm ? -1 : 1, value.Evaluation!.UnsupportedQueryIndex);
        Assert.Equal(userWarm ? 2 : 0, replay.Explanation.Reads.Count);
        Assert.Contains(replay.Explanation.Slots, s => s.Key.Item == "ship" && s.Key.Attribute == 920128);
        Assert.Equal(userWarm ? StaticQueryStatus.Success : StaticQueryStatus.UnsupportedQueryDepth,
            value.Evaluation.Results[1].Status);
    }
}
