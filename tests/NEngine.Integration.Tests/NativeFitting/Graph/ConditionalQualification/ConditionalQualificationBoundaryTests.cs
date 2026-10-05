using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification.ConditionalFixture;

namespace NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification;

public sealed class ConditionalQualificationBoundaryTests
{
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Actual_leaf_warms_only_its_segment_and_its_session(bool qWarm, bool uWarm)
    {
        var files = Files();
        NativeGraphFixture.Definitions(files, rows =>
        {
            for (var i = 0; i < 129; i++)
            {
                var row = InstanceFixture.Attribute(9000 + i); row["defaultValue"] = 1.0;
                if (i < 128) row["minAttributeID"] = 9001 + i;
                rows.Add(row);
            }
        });
        using var f = new EffectFixture(files, EffectFixture.Request());
        EveNativeQualificationRoot[] roots = qWarm
            ? [new("ship", 9128), .. Roots(), new("ship", 9000)] : [.. Roots(), new("ship", 9000)];
        StaticAttributeQuery[] users = uWarm ? [new("bad", 37), new("ship", 9128, true), new("ship", 9000, true)]
            : [new("bad", 37), new("ship", 9000, true), new("ship", 9128, true)];
        var q = Query(f, roots, users, [new(qWarm ? 1 : 0, "module.gun2", "charge.gun2")]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        var interleaved = q.BeginQualifiedEvaluation();
        Drain(s); Drain(e);
        Assert.Empty(interleaved.Reads); Assert.Equal(0, State(interleaved).RecomputeCount);
        Assert.Null(interleaved.Capability);
        var result = s.CompleteUserEvaluation(true); var explained = e.CompleteUserExplanation(true);
        ServiceAssertions.Evaluation(result, explained.Evaluation);
        Assert.Equal(qWarm ? 3 : 1, s.Reads.Count);
        Assert.Equal(qWarm && uWarm ? 2 : 0, result.CompletedRootIndices.Count);
        Assert.Equal(qWarm && !uWarm ? 1 : -1, result.UnsupportedQueryIndex);
        Assert.Equal(StaticQueryStatus.UnknownItem, result.Results[0].Status);
        if (qWarm && !uWarm)
        {
            Assert.Contains(explained.Slots, slot => slot.Key.Attribute == 9000);
            Assert.Empty(explained.Reads);
            Assert.Equal(StaticQueryStatus.UnsupportedQueryDepth, result.Results[1].Status);
            Assert.Equal(StaticQueryStatus.NotEvaluated, result.Results[2].Status);
        }
        if (qWarm && uWarm)
        {
            Assert.Equal(new[] { 1, 2 }, explained.Reads.Select(r => r.RequestIndex));
            Assert.Equal(new[] { 0, 1 }, explained.Reads.Select(r => r.RootOrdinal));
            Assert.Equal(State(s).RecomputeCount, explained.Slots.Count);
        }
        var frozen = NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph;
        Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(() =>
            new DogmaEvaluator(frozen).Evaluate("ship", 9000)).Code);
        var oracle = new DogmaEvaluator(frozen);
        foreach (var read in s.Reads) Bits(oracle.Evaluate(read.Key.Item, read.Key.Attribute).Value, read.Value);
        var userOracle = new DogmaEvaluator(frozen);
        foreach (var read in explained.Reads)
            Bits(userOracle.Evaluate(read.Key.Item, read.Key.Attribute).Value, read.Result.Value);
        if (!qWarm)
        {
            Assert.Equal(1, s.Capability!.ReadIndex); Assert.Equal(4, s.Capability.PlanOrdinal);
            var coldSelector = interleaved.ReadNextQualificationRoot(); Resolve(interleaved, coldSelector);
            var unsupported = interleaved.ReadNextQualificationRoot();
            Assert.Equal(EveNativeQualificationStatus.Unsupported, unsupported.Status);
            Assert.Null(unsupported.Slot); Assert.Null(unsupported.Value);
            Assert.Equal(AttributeFault.None, unsupported.Fault);
            Assert.Single(interleaved.Reads);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Skipping_a_leaf_does_not_warm_later_129_root(bool selected)
    {
        var files = Files(final: selected ? 1 : 0);
        NativeGraphFixture.Definitions(files, rows =>
        {
            for (var i = 0; i < 128; i++)
            {
                var row = InstanceFixture.Attribute(9000 + i); row["defaultValue"] = 1.0;
                row["minAttributeID"] = i < 127 ? 9001 + i : 38; rows.Add(row);
            }
        });
        using var f = new EffectFixture(files, EffectFixture.Request());
        var q = Query(f, [.. Roots(), new("module.gun2", 9000)]);
        var s = q.BeginQualifiedExplanation(); Drain(s);
        var result = s.CompleteUserExplanation(true);
        Assert.Equal(selected ? EveNativeQualificationStatus.Completed : EveNativeQualificationStatus.Unsupported,
            s.Status);
        Assert.Equal(selected ? 5 : 1, s.Reads.Count);
        var oracle = new DogmaEvaluator(NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph);
        foreach (var read in s.Reads) Bits(oracle.Evaluate(read.Key.Item, read.Key.Attribute).Value, read.Value);
        if (!selected)
        {
            Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(() =>
                oracle.Evaluate("module.gun2", 9000)).Code);
            Assert.DoesNotContain(result.Slots, slot => slot.Key.Attribute >= 9000);
        }
        Assert.Equal(selected ? 1 : 0, result.Reads.Count);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void User_fault_and_unsupported_stop_actual_prefix_and_keep_preparation_errors(bool fault)
    {
        var files = Files();
        NativeGraphFixture.Definitions(files, rows =>
        {
            rows.Single(r => r["_key"]!.GetValue<int>() == 37)["minAttributeID"] = fault ? 596 : 37;
            rows.Single(r => r["_key"]!.GetValue<int>() == 547)["defaultValue"] = 1.0;
        });
        using var f = new EffectFixture(files, EffectFixture.Request());
        var q = Query(f, Roots(), [new("bad", 37), new("ship", 99999), new("ship", 547),
            new("ship", 596), new("pilot", 192), new("ship", 37), new("ship", 114)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation(); Drain(s); Drain(e);
        var result = s.CompleteUserEvaluation(true); var explained = e.CompleteUserExplanation(true);
        ServiceAssertions.Evaluation(result, explained.Evaluation);
        Assert.Equal(new[] { StaticQueryStatus.UnknownItem, StaticQueryStatus.UnknownAttribute,
            StaticQueryStatus.DefaultNotAllowed, StaticQueryStatus.MissingValue, StaticQueryStatus.Success,
            fault ? StaticQueryStatus.MissingValue : StaticQueryStatus.UnsupportedCycle,
            StaticQueryStatus.NotEvaluated },
            result.Results.Select(r => r.Status));
        Assert.Equal(fault ? 5 : -1, result.FirstFaultIndex);
        Assert.Equal(fault ? -1 : 5, result.UnsupportedQueryIndex);
        Assert.Equal(fault ? new[] { 4, 5 } : [4], explained.Reads.Select(r => r.RequestIndex));
        Assert.Equal(fault ? new[] { 0, 1 } : [0], explained.Reads.Select(r => r.RootOrdinal));
        Assert.Equal(new[] { 4 }, result.CompletedRootIndices); Assert.Null(s.Capability);
        var oracle = new DogmaEvaluator(NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph);
        Bits(oracle.Evaluate("pilot", 192).Value, result.Results[4].Value);
        Assert.Equal(fault ? "DOGMA_DEFAULT_MISSING" : "DOGMA_CYCLE",
            Assert.Throws<EngineException>(() => oracle.Evaluate("ship", 37)).Code);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(256)] [InlineData(257)]
    public void User_budget_and_duplicate_policy_are_unchanged(int count)
    {
        var files = Files();
        NativeGraphFixture.Definitions(files, rows =>
        {
            for (var i = 0; i < 257; i++)
            { var row = InstanceFixture.Attribute(9000 + i); row["defaultValue"] = 1.0; rows.Add(row); }
        });
        using var f = new EffectFixture(files, EffectFixture.Request());
        var roots = EveNativeQualificationRootAdmission.AdmitWithReloadSpans(f.Plan, Roots(),
            [new(0, "module.gun2", "charge.gun2")]).Plan!;
        var users = Enumerable.Range(9000, count).Select(i => new StaticAttributeQuery("ship", i, true)).ToArray();
        var admission = EveNativeGraphAdmission.CompileExpandedQualified(f.Plan, f.Data, [], users, roots);
        if (count is 0 or 257) Assert.Equal(EveNativeGraphFailure.Budget, admission.Error!.Category);
        else
        {
            var s = admission.Query!.BeginQualifiedEvaluation(); Drain(s);
            var result = s.CompleteUserEvaluation(true); Assert.Equal(count, result.CompletedRootIndices.Count);
            Assert.Equal(count - 1, result.Results[^1].RequestIndex);
        }
        Assert.Equal(EveNativeGraphFailure.Queries, EveNativeGraphAdmission.CompileExpandedQualified(f.Plan,
            f.Data, [], [new("ship", 37), new("ship", 37)], roots).Error!.Category);
    }
}
