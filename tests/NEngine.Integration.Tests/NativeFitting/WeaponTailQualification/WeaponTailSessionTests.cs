using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;

public sealed class WeaponTailSessionTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Later_reload_failure_retains_earlier_tail_current_final_flight_resources_and_warnings(bool missile)
    {
        var files = WeaponTailFixture.Files(missile: missile);
        var request = WeaponTailFixture.Request(); WeaponTailFixture.SecondModule(files, request);
        Value(files, 21, 38, 0); Value(files, 10, 48, 0); Value(files, 10, 49, 2);
        Value(files, 10, 14, 1);
        using var fixture = new EffectFixture(files, request);
        var plan = WeaponTailFixture.Plan(fixture); var session = Query(plan).BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal("EVE_RELOAD_VOLUME", result.Failure!.Code); Assert.False(result.PermitsUserReads);
        Assert.Equal(2, result.CompletedWeaponChecks.Count);
        Assert.Equal(missile ? 2 : 0, result.CompletedMissileFlights.Count);
        var tail = Assert.Single(result.CompletedWeaponTails);
        Assert.Same(result.CompletedWeaponChecks[0], tail.Final); Assert.True(tail.Reload!.Succeeded);
        Assert.Same(result.CompletedWeaponChecks[1], result.Failure.ReloadContext!.Final);
        Assert.Equal(5, result.Resources.Count);
        Assert.Contains(result.Warnings, w => w.Code == "RESOURCE_EXCEEDED");
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("SLOT_UNAVAILABLE", diagnostic.Code); Assert.Equal("a.gun.3", diagnostic.InstanceId);
        Assert.Same(result.Reads[1], Assert.Single(diagnostic.Sources));
        Assert.Equal(result.Plan.RootPlan.Roots.Count, result.Reads.Count);
        WeaponTailAssertions.Actual(result);
        var replay = session.CompleteUserExplanation(false); Assert.Empty(replay.Reads);
        FinalWeaponAssertions.Sources(result, replay.Query, null, replay);
        var saved = tail.Reads.ToArray(); var prefix = result.Reads.ToArray();
        var other = replay.Query.BeginQualifiedEvaluation(); EveOrdinaryQualification.Consume(plan, other);
        Assert.Equal(saved, tail.Reads); Assert.Equal(prefix, result.Reads);
        ExplanationAssertions.ReadOnly(result.CompletedWeaponTails);
        ExplanationAssertions.ReadOnly(result.CompletedMissileFlights);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Qualification_warmed_reload_leaf_cannot_prime_user_depth_eligibility(bool userWarm)
    {
        var files = WeaponTailFixture.Files();
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        for (var i = 0; i < 128; i++)
        {
            var row = InstanceFixture.Attribute(990100 + i); row["defaultValue"] = 1;
            row["minAttributeID"] = i == 127 ? 1795 : 990101 + i; definitions.Add(row);
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request(1));
        var plan = WeaponTailFixture.Plan(fixture);
        StaticAttributeQuery[] users = userWarm
            ? [new("bad", 49), new("module.z.gun.20", 1795), new("module.z.gun.20", 990100, true)]
            : [new("bad", 49), new("module.z.gun.20", 990100, true), new("module.z.gun.20", 1795)];
        var query = Query(plan, users); var evalSession = query.BeginQualifiedEvaluation();
        var explainSession = query.BeginQualifiedExplanation(); var untouched = query.BeginQualifiedEvaluation();
        Assert.Equal(0, ConditionalFixture.State(untouched).RecomputeCount);
        var result = EveOrdinaryQualification.Consume(plan, evalSession);
        var explainedResult = EveOrdinaryQualification.Consume(plan, explainSession);
        Assert.True(result.IsComplete); Assert.True(explainedResult.IsComplete);
        Assert.Equal(0, ConditionalFixture.State(untouched).RecomputeCount); Assert.Empty(untouched.Reads);
        var evaluation = evalSession.CompleteUserEvaluation(true);
        var explanation = explainSession.CompleteUserExplanation(true);
        ServiceAssertions.Evaluation(evaluation, explanation.Evaluation);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.Equal(userWarm ? 2 : 0, evaluation.CompletedRootIndices.Count);
        Assert.Equal(userWarm ? -1 : 1, evaluation.UnsupportedQueryIndex);
        Assert.Equal(userWarm ? StaticQueryStatus.Success : StaticQueryStatus.NotEvaluated,
            evaluation.Results[2].Status);
        if (!userWarm)
        {
            Assert.Equal(StaticQueryStatus.UnsupportedQueryDepth, evaluation.Results[1].Status);
            Assert.Contains(explanation.Slots, s => s.Key.Attribute == 1795);
            Assert.DoesNotContain(explanation.Slots, s => s.Key.Attribute == 990100);
            Assert.Empty(explanation.Reads);
        }
        else
        {
            Assert.Equal(new[] { 1, 2 }, explanation.Reads.Select(r => r.RequestIndex));
            Assert.Equal(new[] { 0, 1 }, explanation.Reads.Select(r => r.RootOrdinal));
        }
        FinalWeaponAssertions.Sources(explainedResult, query, null, explanation);
    }

    [Fact]
    public void Sparse_explanation_retains_same_sources_signed_zero_and_physical_related_slots()
    {
        var files = WeaponTailFixture.Files(missile: true);
        WeaponTailFixture.SelectorEffect(files, 1, 0.9);
        WeaponSourceFixture.Edit(files, "dogmaAttributes", 552, r => r["defaultValue"] = -0.0);
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); var query = Query(plan);
        var session = query.BeginQualifiedExplanation(); var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.True(result.IsComplete); Assert.False(session.IsCompleted);
        var qualificationCount = result.Reads.Count;
        var replay = session.CompleteUserExplanation(true);
        Assert.Same(replay, session.CompleteUserExplanation(true));
        Assert.Throws<InvalidOperationException>(() => session.CompleteUserExplanation(false));
        Assert.Throws<InvalidOperationException>(() => session.ReadNextQualificationRoot());
        Assert.Equal(qualificationCount, result.Reads.Count); Assert.Equal(2, replay.Reads.Count);
        foreach (var flight in result.CompletedMissileFlights)
        {
            var signature = flight.Reads[3]; Assert.Equal(long.MinValue, signature.ValueBits);
            Assert.Null(signature.Source.ExplicitValue);
            Assert.Same(signature.Source.Definition.Record, signature.Source.BaseSource);
            Assert.Equal("declared_dogma_default", signature.Source.Origin);
        }
        Assert.DoesNotContain(replay.Slots, s => s.Key.Attribute is 38 or 161 or 1795);
        Assert.DoesNotContain(replay.Events, e => e.Key.Attribute is 38 or 161 or 1795);
        FinalWeaponAssertions.Sources(result, query, null, replay);
        var eager = AttributeEvaluationReplay.ReplayInitialEvaluation(ConditionalFixture.State(session).Program);
        foreach (var slot in replay.Slots)
        {
            var id = slot.ReplaySlot.Slot;
            Assert.Equal(eager.Slots[id].Fault, slot.ReplaySlot.Fault);
            StaticDataFixture.Bits(eager.Slots[id].Value, slot.ReplaySlot.Value);
            var actual = replay.Events.Where(e => e.ReplayEvent.Slot == id).Select(e => e.ReplayEvent).ToArray();
            var expected = eager.Events.Where(e => e.Slot == id).ToArray(); Assert.Equal(expected, actual);
            for (var i = 0; i < actual.Length; i++)
            {
                StaticDataFixture.Bits(expected[i].Input, actual[i].Input);
                StaticDataFixture.Bits(expected[i].Operand, actual[i].Operand);
                StaticDataFixture.Bits(expected[i].Factor, actual[i].Factor);
                StaticDataFixture.Bits(expected[i].Penalty, actual[i].Penalty);
                StaticDataFixture.Bits(expected[i].Result, actual[i].Result);
            }
        }
        Assert.Contains(replay.Events, e => e.ReplayEvent.RelatedSlot.HasValue);
        foreach (var action in replay.Events.Where(e => e.ReplayEvent.RelatedSlot.HasValue))
            Assert.Equal(replay.Slots.Single(s => s.ReplaySlot.Slot == action.ReplayEvent.RelatedSlot).Key,
                action.RelatedKey);
        var graph = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store,
            query.Selections.Where(s => s.EffectId != 763).ToArray()).Graph;
        // Frozen EveFitting 740-750 synthesizes this binding; 763 is not a Store declaration to resolve.
        foreach (var module in fixture.Plan.Instances.Where(i => i.CategoryId == 7 && i.Online
            && i.OtherId is not null && fixture.Data.TypeDogma.Single(d => d.Record.Id == i.TypeId)
                .Effects.Any(e => e.EffectId == 101)))
            foreach (var attribute in new[] { 114, 116, 117, 118 })
                graph.Modifiers.Add(new($"{module.Id}.pilot-missile-damage.{attribute}", module.OtherId!, 212,
                    module.OtherId!, attribute, 4, false, 763,
                    Formula: new() { Operation = "reference", ItemId = "pilot", AttributeId = 212,
                        RequirePositive = true }));
        var oracle = new DogmaEvaluator(graph);
        foreach (var read in result.Reads)
            StaticDataFixture.Bits(oracle.Evaluate(read.Key.Item, read.Key.Attribute).Value, read.Value);
        var userOracle = new DogmaEvaluator(graph);
        foreach (var read in replay.Reads)
            StaticDataFixture.Bits(userOracle.Evaluate(read.Key.Item, read.Key.Attribute).Value, read.Result.Value);
        var storedSlots = replay.Slots.ToArray(); var storedEvents = replay.Events.ToArray();
        var other = query.BeginQualifiedExplanation(); EveOrdinaryQualification.Consume(plan, other);
        other.CompleteUserExplanation(true);
        Assert.Equal(storedSlots, replay.Slots); Assert.Equal(storedEvents, replay.Events);
        WeaponTailAssertions.Actual(result);
    }
}
