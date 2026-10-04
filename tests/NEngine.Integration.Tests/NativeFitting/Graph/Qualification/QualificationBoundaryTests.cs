using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.Graph.Qualification.QualificationConsumptionTests;

namespace NEngine.Integration.Tests.NativeFitting.Graph.Qualification;

public sealed class QualificationBoundaryTests
{
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Deep_chain_caches_are_independent_and_reordering_does_not_change_graph(bool qWarm, bool uWarm)
    {
        var files = NativeGraphFixture.Files();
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
        EveNativeQualificationRoot[] roots = qWarm ? [new("ship", 9128), new("ship", 9000)]
            : [new("ship", 9000), new("ship", 9128)];
        StaticAttributeQuery[] users = uWarm
            ? [new("bad", 37), new("ship", 9128, true), new("ship", 9000, true)]
            : [new("bad", 37), new("ship", 9000, true), new("ship", 9128, true)];
        var q = Query(f, roots, users); var s = q.BeginQualifiedEvaluation();
        var e = q.BeginQualifiedExplanation();
        var frozen = NativeGraphOracle.Project(f.Plan); var oracle = new DogmaEvaluator(frozen);
        Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(
            () => new DogmaEvaluator(frozen).Evaluate("ship", 9000)).Code);
        while (s.HasNextQualificationRoot)
        {
            var read = s.ReadNextQualificationRoot(); var explained = e.ReadNextQualificationRoot();
            Assert.Equal(read, explained);
            if (read.Status == EveNativeQualificationStatus.Completed)
                Assert.Equal(BitConverter.DoubleToInt64Bits(oracle.Evaluate(read.Key.Item, read.Key.Attribute).Value),
                    read.ValueBits);
        }
        var result = s.CompleteUserEvaluation(true); var explanation = e.CompleteUserExplanation(true);
        Assert.Equal(qWarm ? 2 : 0, s.Reads.Count);
        Assert.Equal(qWarm && uWarm ? 2 : 0, result.CompletedRootIndices.Count);
        Assert.Equal(qWarm && !uWarm ? 1 : -1, result.UnsupportedQueryIndex);
        Assert.Equal(StaticQueryStatus.UnknownItem, result.Results[0].Status);
        Assert.Equal(qWarm ? uWarm ? StaticQueryStatus.Success : StaticQueryStatus.UnsupportedQueryDepth
            : StaticQueryStatus.NotEvaluated, result.Results[1].Status);
        if (qWarm && !uWarm)
        {
            Assert.Contains(explanation.Slots, slot => slot.Key.Attribute == 9000);
            Assert.Empty(explanation.Reads); // Existing qualification slot cannot admit a cold user root.
        }
        if (qWarm && uWarm)
        {
            Assert.Equal(new[] { 1, 2 }, explanation.Reads.Select(r => r.RequestIndex));
            Assert.Equal(new[] { 0, 1 }, explanation.Reads.Select(r => r.RootOrdinal));
            var old = NativeGraphFixture.Query(f, roots: users);
            NativeGraphFixture.Compare(f, old);
            ServiceAssertions.Evaluation(old.Evaluate(), result);
        }
        ServiceAssertions.Evaluation(result, explanation.Evaluation);
        Assert.Equal(NativeGraphFixture.Query(f, roots: users).GraphSha256, q.GraphSha256);
        Assert.Equal(0, qWarm ? 0 : s.Capability!.ReadIndex);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Failed_root_rolls_back_only_its_segment(bool qualificationFailure)
    {
        var files = NativeGraphFixture.Files(modifiers:
        [
            EffectFixture.Modifier(function: "ItemModifier", from: 547, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", from: 596, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", from: 114, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", from: 114, target: 114),
        ]);
        NativeGraphFixture.Definitions(files, rows =>
        {
            rows.Single(r => r["_key"]!.GetValue<int>() == 547)["defaultValue"] = 1.0;
            rows.Single(r => r["_key"]!.GetValue<int>() == 596)["defaultValue"] = 2.0;
        });
        using var f = new EffectFixture(files, EffectFixture.Request());
        EveNativeQualificationRoot[] roots = qualificationFailure
            ? [new("pilot", 192), new("ship", 37)] : [new("ship", 547), new("pilot", 192)];
        var q = Query(f, roots, [new("pilot", 192), new("ship", 37), new("ship", 596, true)],
            [new("ship", 9000)]);
        var result = q.ExplainInitialEvaluation();
        Assert.DoesNotContain(result.Slots, s => s.Key.Item == "ship" && s.Key.Attribute is 37 or 114 or 596);
        Assert.Equal(!qualificationFailure, result.Slots.Any(s => s.Key.Item == "ship" && s.Key.Attribute == 547));
        Assert.Equal(qualificationFailure ? 1 : 2, result.Evaluation.Qualification!.Reads.Count);
        Assert.Equal(qualificationFailure ? 0 : 1, result.Reads.Count);
        Assert.Equal(qualificationFailure ? -1 : 1, result.Evaluation.UnsupportedQueryIndex);
        ServiceAssertions.Evaluation(q.Evaluate(), result.Evaluation);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void User_fault_and_capability_keep_original_indices_after_qualification(bool fault)
    {
        var files = NativeGraphFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "ItemModifier", from: 114, target: 114)]);
        if (fault) NativeGraphFixture.Definitions(files, rows =>
            rows.Single(d => d["_key"]!.GetValue<int>() == 37)["minAttributeID"] = 596);
        using var f = new EffectFixture(files, EffectFixture.Request());
        StaticAttributeQuery[] users = [new("bad", 37), new("pilot", 192), new("ship", 37),
            new("ship", 114), new("charge.gun2", 37), new("ship", 99999)];
        EveNativeEffectSelection[] selections = [new("ship", 9000)];
        var q = Query(f, [new("pilot", 192)], users, selections);
        var old = NativeGraphFixture.Query(f, selections, users);
        NativeGraphFixture.Compare(f, old);
        var result = q.Evaluate(); var explanation = q.ExplainInitialEvaluation();
        ServiceAssertions.Evaluation(old.Evaluate(), result);
        ServiceAssertions.Evaluation(result, explanation.Evaluation);
        Assert.Equal(fault ? 2 : -1, result.FirstFaultIndex); Assert.Equal(3, result.UnsupportedQueryIndex);
        Assert.Equal(new[] { 1, 2 }, explanation.Reads.Select(r => r.RequestIndex));
        Assert.Equal(new[] { 0, 1 }, explanation.Reads.Select(r => r.RootOrdinal));
        Assert.Equal(fault ? AttributeFault.DefaultMissing : AttributeFault.None, result.Results[2].Fault);
        Assert.Single(result.Qualification!.Reads);
    }

    [Fact]
    public void Explicit_zero_unit_is_real_and_interleaved_sessions_own_their_states()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, rows =>
            rows.Single(d => d["_key"]!.GetValue<int>() == 37)["unitID"] = 0);
        InstanceFixture.Rows(files, "dogmaUnits",
            new System.Text.Json.Nodes.JsonObject { ["_key"] = 0, ["name"] = "Identity zero" },
            new System.Text.Json.Nodes.JsonObject { ["_key"] = 1, ["name"] = "Meter" });
        using var f = new EffectFixture(files, EffectFixture.Request());
        var q = Query(f, [new("ship", 37), new("pilot", 192)]);
        var a = q.BeginQualifiedEvaluation(); var b = q.BeginQualifiedEvaluation();
        var c = q.BeginQualifiedExplanation(); var d = q.BeginQualifiedExplanation();
        var read = a.ReadNextQualificationRoot(); c.ReadNextQualificationRoot();
        Assert.Empty(b.Reads); Assert.Empty(d.Reads);
        Assert.Same(f.Data.Units.Single(u => u.Record.Id == 0), read.Source.Unit);
        b.ReadNextQualificationRoot(); b.ReadNextQualificationRoot();
        d.ReadNextQualificationRoot(); d.ReadNextQualificationRoot();
        var denied = a.CompleteUserEvaluation(false); var deniedExplain = c.CompleteUserExplanation(false);
        Assert.Empty(denied.CompletedRootIndices); Assert.Empty(deniedExplain.Reads);
        var allowed = b.CompleteUserEvaluation(true); var allowedExplain = d.CompleteUserExplanation(true);
        Assert.Single(allowed.CompletedRootIndices); Assert.Single(allowedExplain.Reads);
        ServiceAssertions.Evaluation(allowed, allowedExplain.Evaluation);
        Assert.Single(a.Reads); Assert.Single(c.Reads); Assert.Equal(2, b.Reads.Count); Assert.Equal(2, d.Reads.Count);
        Assert.Throws<InvalidOperationException>(() => b.CompleteUserExplanation(true));
        Assert.Throws<InvalidOperationException>(() => d.CompleteUserEvaluation(true));
    }
}
