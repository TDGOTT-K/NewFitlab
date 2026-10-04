using System.Reflection;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph.Qualification;

public sealed class QualificationConsumptionTests
{
    internal static AdmittedEveNativeQuery Query(EffectFixture f, EveNativeQualificationRoot[] roots,
        StaticAttributeQuery[]? users = null, EveNativeEffectSelection[]? selections = null)
    {
        var admission = EveNativeQualificationRootAdmission.Admit(f.Plan, roots);
        Assert.Null(admission.Error);
        var expansions = (selections ?? []).Select(s =>
            EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, s.SourceId, s.EffectId).Expansion!).ToArray();
        var result = EveNativeGraphAdmission.CompileExpandedQualified(f.Plan, f.Data, expansions,
            users ?? [new("ship", 37)], admission.Plan!);
        Assert.Null(result.Error);
        var query = Assert.IsType<AdmittedEveNativeQuery>(result.Query);
        Assert.Same(admission.Plan, query.QualificationRootPlan);
        for (var i = 0; i < expansions.Length; i++) Assert.Same(expansions[i], query.Expansions[i]);
        return query;
    }

    [Fact]
    public void Duplicate_overlap_reads_share_one_state_and_one_replay_with_real_sources()
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var q = Query(f, [new("ship", 37), new("ship", 37)],
            [new("bad", 37), new("ship", 37), new("ship", 114)], [new("module.gun2", 9000)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        Assert.Empty(s.Reads); Assert.Empty(e.Reads);
        var state = Assert.IsType<AttributeState>(typeof(EveNativeQualificationSession)
            .GetField("state", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(s));
        var count = state.RecomputeCount;
        Assert.Equal(state.Program.SlotCount, count);
        var a = s.ReadNextQualificationRoot(); var b = s.ReadNextQualificationRoot();
        var ra = e.ReadNextQualificationRoot(); var rb = e.ReadNextQualificationRoot();
        Assert.Equal(a.Slot, b.Slot); Assert.Equal(a.ValueBits, b.ValueBits);
        Assert.Equal(a.ValueBits, ra.ValueBits); Assert.Equal(b.ValueBits, rb.ValueBits);
        var frozen = NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph;
        Assert.Equal(BitConverter.DoubleToInt64Bits(new DogmaEvaluator(frozen).Evaluate("ship", 37).Value),
            a.ValueBits);
        var result = s.CompleteUserEvaluation(true); var explain = e.CompleteUserExplanation(true);
        ServiceAssertions.Evaluation(result, explain.Evaluation);
        Assert.Equal(a.ValueBits, result.Results[1].ValueBits);
        Assert.Equal(new[] { 1, 2 }, explain.Reads.Select(r => r.RequestIndex));
        Assert.Equal(new[] { 0, 1 }, explain.Reads.Select(r => r.RootOrdinal));
        Assert.Equal(a.Slot, explain.Reads[0].Slot);
        Assert.Equal(count, state.RecomputeCount);
        Assert.Same(result, s.CompleteUserEvaluation(true));
        Assert.Same(explain, e.CompleteUserExplanation(true));
        Assert.Equal(count, state.RecomputeCount);
        Assert.Throws<InvalidOperationException>(() => s.CompleteUserEvaluation(false));
        Assert.Throws<InvalidOperationException>(() => e.CompleteUserExplanation(false));
        Assert.Throws<InvalidOperationException>(() => s.ReadNextQualificationRoot());
        Assert.Throws<InvalidOperationException>(() => e.ReadNextQualificationRoot());
        foreach (var slot in explain.Slots)
        {
            Assert.Single(explain.Events, ev => ev.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && ev.ReplayEvent.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(explain.Events, ev => ev.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && ev.ReplayEvent.Kind == AttributeReplayKind.SlotEnd);
        }
        var source = a.Source; var target = explain.Slots.Single(t => t.Key == a.Key);
        Assert.Same(target.Item, source.Item); Assert.Same(target.Definition, source.Definition);
        Assert.Same(target.Unit, source.Unit); Assert.Same(target.ExplicitValue, source.ExplicitValue);
        Assert.Same(target.BaseSource, source.BaseSource); Assert.Equal(target.Origin, source.Origin);
        Assert.NotEmpty(source.BaseSource!.Sources); Assert.NotEmpty(source.Definition.Record.Sources);
        Assert.Same(result.Results[1].Modifiers, source.Modifiers);
        var edge = Assert.Single(source.Modifiers);
        Assert.Same(q.Expansions[0].Edges[0], edge.Edge);
        Assert.Same(q.Expansions[0].EffectSource, edge.EffectSource);
        Assert.Same(edge, explain.Events.First(x => x.Modifier is not null).Modifier);
        ExplanationAssertions.ReadOnly(s.Reads); ExplanationAssertions.ReadOnly(e.Reads);
        ExplanationAssertions.ReadOnly(result.Qualification!.Reads);
        ExplanationAssertions.ReadOnly(source.Modifiers);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Consumer_can_stop_before_later_fault_and_never_drain_suffix(bool release)
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var q = Query(f, [new("ship", 37), new("ship", 596)],
            [new("bad", 37), new("ship", 999999), new("ship", 596), new("ship", 37)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        Assert.Empty(s.Reads); Assert.Empty(e.Reads);
        s.ReadNextQualificationRoot(); e.ReadNextQualificationRoot();
        var result = s.CompleteUserEvaluation(release); var explain = e.CompleteUserExplanation(release);
        Assert.Equal(EveNativeQualificationStatus.BlockedByConsumer, s.Status);
        Assert.Single(s.Reads); Assert.Single(e.Reads); Assert.Empty(explain.Reads);
        Assert.Equal(new[] { StaticQueryStatus.UnknownItem, StaticQueryStatus.UnknownAttribute,
            StaticQueryStatus.MissingValue, StaticQueryStatus.NotEvaluated }, result.Results.Select(r => r.Status));
        Assert.Empty(result.CompletedRootIndices); Assert.Equal(-1, result.FirstFaultIndex);
        ServiceAssertions.Evaluation(result, explain.Evaluation);
        Assert.Same(result, s.CompleteUserEvaluation(release));
        Assert.Same(explain, e.CompleteUserExplanation(release));
        Assert.Throws<InvalidOperationException>(() => s.ReadNextQualificationRoot());
        Assert.Throws<InvalidOperationException>(() => e.ReadNextQualificationRoot());
        Assert.Throws<InvalidOperationException>(() => s.CompleteUserEvaluation(!release));
        Assert.Throws<InvalidOperationException>(() => e.CompleteUserExplanation(!release));
        Assert.Single(result.Qualification!.Reads);
        // An independent session really reaches the later fault; it cannot affect the closed history.
        var other = q.BeginQualifiedEvaluation(); other.ReadNextQualificationRoot();
        Assert.Equal(AttributeFault.DefaultMissing, other.ReadNextQualificationRoot().Fault);
        Assert.Single(result.Qualification.Reads);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Qualification_numeric_fault_precedes_later_capability_without_user_fault_index(bool numericFault)
    {
        var files = NativeGraphFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "ItemModifier", from: 114, target: 114)]);
        using var f = new EffectFixture(files, EffectFixture.Request());
        var q = Query(f, [new("ship", numericFault ? 596 : 37), new("ship", 114), new("pilot", 192)],
            [new("bad", 37), new("ship", 37)], [new("ship", 9000)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        Assert.Equal(1, s.Capability!.ReadIndex);
        Assert.Equal(NEngine.Dogma.GraphError.UnsupportedCycle, s.Capability.Error);
        var first = s.ReadNextQualificationRoot(); e.ReadNextQualificationRoot();
        if (numericFault)
        {
            Assert.Equal(AttributeFault.DefaultMissing, first.Fault);
            Assert.Equal(EveNativeQualificationStatus.Faulted, s.Status);
            var oracle = new DogmaEvaluator(NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph);
            Assert.Equal("DOGMA_DEFAULT_MISSING", Assert.Throws<EngineException>(
                () => oracle.Evaluate("ship", 596)).Code);
        }
        else
        {
            var attempt = s.ReadNextQualificationRoot(); var explained = e.ReadNextQualificationRoot();
            Assert.Equal(EveNativeQualificationStatus.Unsupported, attempt.Status);
            Assert.Equal(attempt, explained); Assert.Null(attempt.Slot); Assert.Null(attempt.ValueBits);
            Assert.Equal(AttributeFault.None, attempt.Fault); Assert.Equal(s.Capability.Location, attempt.Location);
        }
        Assert.Single(s.Reads); Assert.Single(e.Reads); Assert.False(s.HasNextQualificationRoot);
        var result = s.CompleteUserEvaluation(true); var explain = e.CompleteUserExplanation(true);
        Assert.Empty(explain.Reads); Assert.Empty(result.CompletedRootIndices);
        Assert.Equal(-1, result.FirstFaultIndex); Assert.Equal(-1, result.UnsupportedQueryIndex);
        Assert.Equal(StaticQueryStatus.UnknownItem, result.Results[0].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Results[1].Status);
        ServiceAssertions.Evaluation(result, explain.Evaluation);
        ServiceAssertions.Evaluation(result, q.Evaluate());
        Assert.Equal(s.Status, q.Evaluate().Qualification!.Status);
    }

    [Fact]
    public void Declared_default_and_missing_value_keep_actual_sources_and_faults()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, rows => rows.Single(d => d["_key"]!.GetValue<int>() == 547)
            ["defaultValue"] = -0.0);
        using var f = new EffectFixture(files, EffectFixture.Request());
        var q = Query(f, [new("ship", 547), new("ship", 596)]);
        var s = q.BeginQualifiedExplanation();
        var declared = s.ReadNextQualificationRoot(); var missing = s.ReadNextQualificationRoot();
        Assert.Equal(long.MinValue, declared.ValueBits); Assert.Null(declared.Source.ExplicitValue);
        Assert.Equal("declared_dogma_default", declared.Source.Origin);
        Assert.Same(declared.Source.Definition.Record, declared.Source.BaseSource);
        Assert.Null(missing.Value); Assert.Null(missing.Source.Origin); Assert.Null(missing.Source.BaseSource);
        Assert.Equal(AttributeFault.DefaultMissing, missing.Fault);
        var result = s.CompleteUserExplanation(true);
        Assert.Empty(result.Reads); Assert.Equal(-1, result.Evaluation.FirstFaultIndex);
        Assert.Equal(EveNativeQualificationStatus.Faulted, result.Evaluation.Qualification!.Status);
    }
}
