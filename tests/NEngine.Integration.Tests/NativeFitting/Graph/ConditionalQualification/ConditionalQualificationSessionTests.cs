using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification.ConditionalFixture;

namespace NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification;

public sealed class ConditionalQualificationSessionTests
{
    [Theory]
    [InlineData(0, 1)] [InlineData(1, 0)] [InlineData(1, 2)] [InlineData(0, -0.0)]
    public void Final_selector_controls_actual_reads_and_sparse_trace(double raw, double final)
    {
        using var f = new EffectFixture(Files(raw, final), EffectFixture.Request());
        var q = Query(f, roots: [.. Roots(), new("ship", 114), new("ship", 114)],
            users: [new("module.gun2", 56), new("ship", 114)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        Assert.Equal(0, State(s).RecomputeCount); Assert.Equal(0, State(e).RecomputeCount);
        var backend = Backend(e);
        object Field(string name) => backend.GetType().GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(backend)!;
        Assert.NotSame(Field("qualification"), Field("user"));
        Assert.Equal(State(e).Program.SlotCount, Assert.IsType<int[]>(Field("slots")).Length);
        var recorder = Field("recorder");
        var events = recorder.GetType().GetField("events",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(recorder)!;
        Assert.Empty(Assert.IsType<List<AttributeReplayEvent>>(events));
        Assert.Empty(s.Reads); Assert.Empty(e.Reads); Assert.Null(s.Capability); Assert.Null(e.Capability);
        var a = s.ReadNextQualificationRoot(); var b = e.ReadNextQualificationRoot();
        Bits(final, a.Value); Assert.Equal(a, b);
        Assert.False(s.HasNextQualificationRoot); Assert.False(e.HasNextQualificationRoot);
        Assert.Throws<InvalidOperationException>(() => s.ReadNextQualificationRoot());
        Assert.Throws<InvalidOperationException>(() => Resolve(s, b));
        Resolve(s, a); Resolve(e, b);
        Assert.Throws<InvalidOperationException>(() => Resolve(s, a));
        Drain(s); Drain(e);
        var expectedOrdinals = final == 1 ? new[] { 0, 1, 2, 3, 4, 5 } : [0, 4, 5];
        Assert.Equal(expectedOrdinals, s.Reads.Select(r => r.PlanOrdinal!.Value));
        Assert.Equal(Enumerable.Range(0, s.Reads.Count), s.Reads.Select(r => r.ReadIndex));
        var count = State(s).RecomputeCount;
        var result = s.CompleteUserEvaluation(true); var explain = e.CompleteUserExplanation(true);
        Assert.Equal(count, State(s).RecomputeCount); // User roots overlap previously initialized slots.
        Assert.Equal(State(e).RecomputeCount, explain.Slots.Count);
        ServiceAssertions.Evaluation(result, explain.Evaluation);
        var frozen = NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph;
        var qualificationOracle = new DogmaEvaluator(frozen);
        foreach (var read in s.Reads)
            Bits(qualificationOracle.Evaluate(read.Key.Item, read.Key.Attribute).Value, read.Value);
        var userOracle = new DogmaEvaluator(frozen);
        foreach (var value in result.Results) Bits(userOracle.Evaluate(value.Query.ItemId,
            value.Query.AttributeId).Value, value.Value);
        Assert.Equal(final == 1, explain.Slots.Any(x => x.Key == new AttributeKey("module.gun2", 38)));
        Assert.Equal(new[] { 0, 1 }, explain.Reads.Select(r => r.RootOrdinal));
        var original = s.Reads[0].Source;
        var projected = explain.Slots.Single(x => x.Key == s.Reads[0].Key);
        Assert.Same(original.Item, projected.Item); Assert.Same(original.Definition, projected.Definition);
        Assert.Same(original.Unit, projected.Unit); Assert.Same(original.ExplicitValue, projected.ExplicitValue);
        Assert.Same(original.BaseSource, projected.BaseSource); Assert.Equal(original.Origin, projected.Origin);
        Assert.Same(original.Modifiers, result.Results[0].Modifiers);
        Assert.Same(original.Modifiers[0], explain.Events.First(x => x.Modifier is not null).Modifier);
        CheckSparse(explain, State(e).Program);
        Assert.Same(result, s.CompleteUserEvaluation(true)); Assert.Same(explain, e.CompleteUserExplanation(true));
        Assert.Throws<InvalidOperationException>(() => s.CompleteUserEvaluation(false));
        Assert.Throws<InvalidOperationException>(() => e.CompleteUserExplanation(false));
        Assert.Throws<InvalidOperationException>(() => s.CompleteUserExplanation(true));
        Assert.Throws<InvalidOperationException>(() => e.CompleteUserEvaluation(true));
        Assert.Throws<InvalidOperationException>(() => Resolve(s, a));
        Assert.Throws<InvalidOperationException>(() => e.ReadNextQualificationRoot());
        ExplanationAssertions.ReadOnly(explain.Slots); ExplanationAssertions.ReadOnly(explain.Events);
        ExplanationAssertions.ReadOnly(explain.Reads); ExplanationAssertions.ReadOnly(result.Qualification!.Reads);
    }

    [Theory]
    [InlineData("fault", false)] [InlineData("fault", true)]
    [InlineData("cycle", false)] [InlineData("cycle", true)]
    [InlineData("depth", false)] [InlineData("depth", true)]
    public void Skipped_tail_never_attempts_fault_cycle_or_depth_and_selected_tail_stops(string tail, bool selected)
    {
        using var f = new EffectFixture(Files(selected ? 0 : 1, selected ? 1 : 0, tail), EffectFixture.Request());
        var q = Query(f); var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        Assert.Null(s.Capability); Drain(s); Drain(e);
        var result = s.CompleteUserEvaluation(true); var explained = e.CompleteUserExplanation(true);
        ServiceAssertions.Evaluation(result, explained.Evaluation);
        if (!selected)
        {
            Assert.Equal(new[] { 0, 4 }, s.Reads.Select(r => r.PlanOrdinal!.Value));
            Assert.Single(result.CompletedRootIndices); Assert.Null(s.Capability);
            Assert.DoesNotContain(explained.Slots, slot => slot.Key.Attribute is 38 or 161 or 1795);
        }
        else
        {
            var oracle = new DogmaEvaluator(NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph);
            oracle.Evaluate("module.gun2", 56);
            Assert.Equal(tail == "fault" ? "DOGMA_DEFAULT_MISSING" : "DOGMA_CYCLE",
                Assert.Throws<EngineException>(() => oracle.Evaluate("module.gun2", 38)).Code);
            Assert.Empty(result.CompletedRootIndices); Assert.Empty(explained.Reads);
            Assert.Equal(-1, result.FirstFaultIndex); Assert.Equal(-1, result.UnsupportedQueryIndex);
            Assert.Equal(tail == "fault" ? 2 : 1, s.Reads.Count);
            Assert.Equal(tail == "fault" ? EveNativeQualificationStatus.Faulted
                : EveNativeQualificationStatus.Unsupported, s.Status);
            if (tail == "fault")
            { Assert.Null(s.Capability); Assert.Equal(AttributeFault.DefaultMissing, s.Reads[1].Fault); }
            else
            {
                Assert.Equal(1, s.Capability!.ReadIndex); Assert.Equal(1, s.Capability.PlanOrdinal);
                Assert.Equal(tail == "cycle" ? GraphError.UnsupportedCycle : GraphError.UnsupportedQueryDepth,
                    s.Capability.Error);
            }
            Assert.DoesNotContain(explained.Slots,
                slot => slot.Key.Item == "ship" && slot.Key.Attribute == 37);
        }
        var cold = q.BeginQualifiedEvaluation(); Assert.Null(cold.Capability);
        Assert.Equal(0, State(cold).RecomputeCount);
        Assert.Throws<InvalidOperationException>(() => q.Evaluate());
        Assert.Throws<InvalidOperationException>(() => q.ExplainInitialEvaluation());
    }

    [Fact]
    public void Multiple_spans_pause_independently_and_require_the_current_selector_reference()
    {
        using var f = new EffectFixture(Files(1, 0), EffectFixture.Request());
        var q = Query(f, roots: [.. Roots(), .. Roots("module.gun10", "charge.gun10"), new("ship", 114)],
            spans: [new(0, "module.gun2", "charge.gun2"), new(4, "module.gun10", "charge.gun10")]);
        var s = q.BeginQualifiedExplanation();
        var first = s.ReadNextQualificationRoot(); Resolve(s, first);
        var second = s.ReadNextQualificationRoot();
        Assert.Equal(4, second.PlanOrdinal); Assert.Equal(1, second.ReadIndex);
        Assert.Throws<InvalidOperationException>(() => Resolve(s, first));
        Assert.Throws<InvalidOperationException>(() => Resolve(s, second with { }));
        Resolve(s, second); Drain(s);
        var explained = s.CompleteUserExplanation(true);
        Assert.Equal(new[] { 0, 4, 5, 6, 7, 8 }, s.Reads.Select(r => r.PlanOrdinal!.Value));
        Assert.Equal(Enumerable.Range(0, 6), s.Reads.Select(r => r.ReadIndex));
        Assert.DoesNotContain(explained.Slots, x => x.Key.Item == "module.gun2" && x.Key.Attribute == 38);
        Assert.Contains(explained.Slots, x => x.Key.Item == "module.gun10" && x.Key.Attribute == 38);
        var oracle = new DogmaEvaluator(NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph);
        foreach (var read in s.Reads) Bits(oracle.Evaluate(read.Key.Item, read.Key.Attribute).Value, read.Value);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Faulted_or_unsupported_selector_never_becomes_a_pending_decision(bool cycle)
    {
        var files = Files();
        NativeGraphFixture.Definitions(files, rows =>
            rows.Single(r => r["_key"]!.GetValue<int>() == 56)["minAttributeID"] = cycle ? 56 : 596);
        using var f = new EffectFixture(files, EffectFixture.Request());
        var s = Query(f).BeginQualifiedExplanation();
        Assert.Null(s.Capability);
        var read = s.ReadNextQualificationRoot();
        Assert.Equal(0, read.PlanOrdinal); Assert.Equal(0, read.ReadIndex);
        Assert.Throws<InvalidOperationException>(() => Resolve(s, read));
        var result = s.CompleteUserExplanation(true);
        Assert.Empty(result.Reads); Assert.Equal(cycle ? 0 : 1, s.Reads.Count);
        if (cycle)
        {
            Assert.Empty(result.Slots); Assert.Empty(result.Events); Assert.Equal(0, s.Capability!.PlanOrdinal);
            Assert.Null(read.Slot); Assert.Null(read.Value); Assert.Equal(AttributeFault.None, read.Fault);
        }
        else
        { Assert.Null(s.Capability); Assert.Equal(AttributeFault.DefaultMissing, read.Fault); Assert.Null(read.Value); }
    }

    [Fact]
    public void Sparse_sources_keep_explicit_zero_unit_declared_signed_zero_and_physical_related_ids()
    {
        var files = Files();
        NativeGraphFixture.Definitions(files, rows =>
        {
            rows.Single(r => r["_key"]!.GetValue<int>() == 37)["unitID"] = 0;
            rows.Single(r => r["_key"]!.GetValue<int>() == 547)["defaultValue"] = -0.0;
        });
        NEngine.Integration.Tests.NativeFitting.Input.InstanceFixture.Rows(files, "dogmaUnits",
            new System.Text.Json.Nodes.JsonObject { ["_key"] = 0, ["name"] = "Zero" },
            new System.Text.Json.Nodes.JsonObject { ["_key"] = 1, ["name"] = "Meter" });
        using var f = new EffectFixture(files, EffectFixture.Request());
        var q = Query(f, [.. Roots(), new("ship", 37), new("ship", 547)],
            [new("ship", 37), new("ship", 547, true)]);
        var e = q.BeginQualifiedExplanation(); Drain(e);
        var explained = e.CompleteUserExplanation(true);
        Assert.Same(f.Data.Units.Single(u => u.Record.Id == 0), e.Reads[1].Source.Unit);
        Assert.Null(e.Reads[2].Source.Unit); Assert.Null(e.Reads[2].Source.ExplicitValue);
        Assert.Equal(long.MinValue, e.Reads[2].ValueBits);
        Assert.Same(e.Reads[2].Source.Definition.Record, e.Reads[2].Source.BaseSource);
        Assert.Equal("declared_dogma_default", e.Reads[2].Source.Origin);
        CheckSparse(explained, State(e).Program);
        var oracle = new DogmaEvaluator(NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph);
        foreach (var read in e.Reads) Bits(oracle.Evaluate(read.Key.Item, read.Key.Attribute).Value, read.Value);
        foreach (var action in explained.Events.Where(a => a.ReplayEvent.RelatedSlot.HasValue))
            Assert.Equal(explained.Slots.Single(s => s.ReplaySlot.Slot == action.ReplayEvent.RelatedSlot).Key,
                action.RelatedKey);
    }

    [Theory]
    [InlineData(0, true)] [InlineData(1, true)] [InlineData(2, true)] [InlineData(3, false)]
    public void Early_pending_and_denied_completion_never_attempt_users(int stage, bool release)
    {
        using var f = new EffectFixture(Files(), EffectFixture.Request());
        var q = Query(f, users: [new("bad", 37), new("ship", 99999), new("ship", 596),
            new("ship", 547), new("ship", 37)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        if (stage > 0)
        {
            var a = s.ReadNextQualificationRoot(); var b = e.ReadNextQualificationRoot();
            if (stage > 1) { Resolve(s, a); Resolve(e, b); }
            if (stage > 2) { Drain(s); Drain(e); }
        }
        var count = State(e).RecomputeCount;
        var result = s.CompleteUserEvaluation(release); var explained = e.CompleteUserExplanation(release);
        Assert.Equal(count, State(e).RecomputeCount); Assert.Empty(explained.Reads);
        Assert.Equal(EveNativeQualificationStatus.BlockedByConsumer, s.Status);
        Assert.Equal(new[] { StaticQueryStatus.UnknownItem, StaticQueryStatus.UnknownAttribute,
            StaticQueryStatus.MissingValue, StaticQueryStatus.MissingValue, StaticQueryStatus.NotEvaluated },
            result.Results.Select(r => r.Status));
        Assert.Equal(-1, result.UnsupportedQueryIndex); Assert.Equal(-1, result.FirstFaultIndex);
        Assert.Same(explained, e.CompleteUserExplanation(release));
        var frozenEvents = explained.Events.ToArray(); var frozenReads = result.Qualification!.Reads.ToArray();
        var other = q.BeginQualifiedExplanation(); Drain(other); other.CompleteUserExplanation(true);
        Assert.Equal(frozenEvents, explained.Events); Assert.Equal(frozenReads, result.Qualification.Reads);
        Assert.Throws<InvalidOperationException>(() => Resolve(s, s.Reads.FirstOrDefault()!));
        Assert.Throws<InvalidOperationException>(() => s.CompleteUserEvaluation(!release));
    }

    private static void CheckSparse(EveNativeQueryExplanation e, AttributeProgram program)
    {
        var eager = AttributeEvaluationReplay.ReplayInitialEvaluation(program);
        var ids = e.Slots.Select(s => s.ReplaySlot.Slot).ToArray();
        Assert.Equal(ids.Order(), ids);
        foreach (var slot in e.Slots)
        {
            var item = e.Query.InstancePlan.Instances.Single(i => i.Id == slot.Key.Item);
            var definition = e.Query.InstancePlan.Definitions.Single(d => d.Record.Id == slot.Key.Attribute);
            item.Attributes.TryGetValue(slot.Key.Attribute, out var value);
            Assert.Same(item, slot.Item); Assert.Same(definition, slot.Definition);
            Assert.Same(value, slot.ExplicitValue);
            Assert.Same(value?.Source ?? (definition.DefaultValue.HasValue ? definition.Record : null),
                slot.BaseSource);
            Assert.Equal(value?.Origin ?? (definition.DefaultValue.HasValue ? "declared_dogma_default" : null),
                slot.Origin);
            Assert.Same(definition.UnitId is int unit ? e.Query.InstancePlan.Data.Units.Single(u => u.Record.Id == unit)
                : null, slot.Unit);
            var id = slot.ReplaySlot.Slot;
            Assert.Equal(eager.Slots[id].Fault, slot.ReplaySlot.Fault);
            Bits(eager.Slots[id].Value, slot.ReplaySlot.Value);
            var actual = e.Events.Where(a => a.ReplayEvent.Slot == id).Select(a => a.ReplayEvent).ToArray();
            var expected = eager.Events.Where(a => a.Slot == id).ToArray();
            Assert.Equal(expected, actual);
            for (var i = 0; i < actual.Length; i++)
            {
                Bits(expected[i].Input, actual[i].Input); Bits(expected[i].Operand, actual[i].Operand);
                Bits(expected[i].Factor, actual[i].Factor); Bits(expected[i].Penalty, actual[i].Penalty);
                Bits(expected[i].Result, actual[i].Result);
            }
            Assert.Single(actual, a => a.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(actual, a => a.Kind == AttributeReplayKind.SlotEnd);
        }
        Assert.All(e.Events, a => Assert.Contains(a.ReplayEvent.Slot, ids));
        Assert.All(e.Events.Where(a => a.ReplayEvent.RelatedSlot.HasValue),
            a => Assert.Contains(a.ReplayEvent.RelatedSlot!.Value, ids));
    }
}
