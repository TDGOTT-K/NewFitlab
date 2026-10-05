using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;

public sealed class EmptyDroneSessionTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Skipped_tail_continues_suffix_and_interleaved_sessions_keep_closed_sources(bool explain)
    {
        var mixed = new MixedTailCase("skip", Target56: true, GunCapacity: 0);
        var changes = new JsonArray(); var files = EmptyDroneFixture.Files("negative-zero", changes, mixed);
        var input = MixedTailCases.Input(mixed);
        using var fixture = new WeaponFixture(files, input);
        var plan = EmptyDroneFixture.Plan(fixture.Plan); var query = EmptyDroneFixture.Query(plan);
        var first = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var second = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, first);
        Assert.Empty(second.Reads); Assert.True(result.PermitsUserReads);
        var prefix = result.Reads.ToArray(); var rows = result.Resources.ToArray();
        Assert.Equal(plan.RootPlan.Roots.Count - 3, result.Reads.Count);
        Assert.Equal("ONE_CHARGE_PER_ACTIVATION_REQUIRED", result.CompletedWeaponTails[0].Reason);
        var suffix = result.Reads.TakeLast(3).ToArray();
        Assert.Equal(new[] { 352, 283, 1271 }, suffix.Select(r => r.Key.Attribute));
        for (var i = 0; i < suffix.Length; i++)
        {
            Assert.Equal(plan.RootPlan.Roots.Count - 3 + i, suffix[i].PlanOrdinal);
            Assert.Equal(suffix[i].PlanOrdinal - 3, suffix[i].ReadIndex);
            Assert.Equal(long.MinValue, suffix[i].ValueBits);
        }
        EmptyDroneResourceQualificationTests.Sources(result, fixture);
        var other = EveOrdinaryQualification.Consume(plan, second);
        Assert.Equal(prefix, result.Reads); Assert.Equal(rows, result.Resources);
        Assert.NotSame(result.Reads, other.Reads);
        Assert.Equal(result.Reads.Select(r => r.ValueBits), other.Reads.Select(r => r.ValueBits));
        if (explain)
        {
            var replay = first.CompleteUserExplanation(true);
            Assert.Same(replay, first.CompleteUserExplanation(true));
            Assert.Equal(2, replay.Reads.Count);
            Assert.DoesNotContain(replay.Events, e => e.Key.Item == "module.z.gun.20"
                && e.Key.Attribute is 38 or 1795);
            foreach (var read in suffix)
            {
                var slot = replay.Slots.Single(s => s.Key == read.Key);
                Assert.Same(read.Source.Item, slot.Item);
                Assert.Same(read.Source.Definition, slot.Definition);
                Assert.Same(read.Source.BaseSource, slot.BaseSource);
                StaticDataFixture.Bits(read.Value, slot.ReplaySlot.Value);
            }
            second.CompleteUserExplanation(true);
        }
        else
        {
            var evaluation = first.CompleteUserEvaluation(true);
            Assert.Same(evaluation, first.CompleteUserEvaluation(true));
            second.CompleteUserEvaluation(true);
        }
        Assert.Throws<InvalidOperationException>(() => first.ReadNextQualificationRoot());
        Assert.Equal(prefix, result.Reads);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Tail_failure_masks_entire_suffix_and_keeps_completed_stages(bool explain)
    {
        var mixed = new MixedTailCase("flight-first", MissileFirst: true, Flight: 0, Skill: -20);
        var files = EmptyDroneFixture.Files("count-unit", new JsonArray(), mixed);
        using var fixture = new WeaponFixture(files, MixedTailCases.Input(mixed));
        var plan = EmptyDroneFixture.Plan(fixture.Plan); var query = EmptyDroneFixture.Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal("EVE_MISSILE_FLIGHT", result.Failure!.Code);
        Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedWeaponTails);
        Assert.Empty(result.CompletedMissileFlights); Assert.Equal(5, result.Resources.Count);
        Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 352 or 283 or 1271);
        if (explain)
        {
            var replay = session.CompleteUserExplanation(false); Assert.Empty(replay.Reads);
            Assert.DoesNotContain(replay.Slots, s => s.Key.Attribute is 352 or 283 or 1271);
        }
        else Assert.Empty(session.CompleteUserEvaluation(false).CompletedRootIndices);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Zero_pairs_still_consume_suffix_without_spans(bool explain)
    {
        var files = EmptyDroneFixture.Files("nonzero", new JsonArray());
        var request = JsonNode.Parse(MixedTailCases.Input(new("empty")))!.AsObject();
        request["items"] = new JsonArray();
        using var fixture = new WeaponFixture(files, Encoding.UTF8.GetBytes(request.ToJsonString()));
        var plan = EmptyDroneFixture.Plan(fixture.Plan);
        Assert.Empty(plan.TailPlan!.Pairs); Assert.Empty(plan.RootPlan.ReloadSpans);
        var query = EmptyDroneFixture.Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.True(result.IsComplete); Assert.Empty(result.CompletedWeaponTails);
        Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
        Assert.All(result.Reads, r => Assert.Null(r.PlanOrdinal));
        Assert.Equal(plan.GroupPlan!.Hardpoints.Count + 6, result.Resources.Count);
        Assert.Equal(new[] { "droneBay", "droneBandwidth", "activeDrones" },
            result.Resources.Skip(3).Take(3).Select(r => r.Id));
        if (explain) Assert.Equal(2, session.CompleteUserExplanation(true).Reads.Count);
        else Assert.Equal(2, session.CompleteUserEvaluation(true).CompletedRootIndices.Count);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Qualification_depth_128_is_independent_of_user_depth_129(bool userWarm)
    {
        var files = EmptyDroneFixture.Files("natural", new JsonArray());
        EmptyDroneFixture.Depth(files, 128, userRoot: true);
        using var fixture = new WeaponFixture(files, MixedTailCases.Input(new("depth")));
        var plan = EmptyDroneFixture.Plan(fixture.Plan);
        StaticAttributeQuery[] users = userWarm
            ? [new("pilot", 352, true), new("pilot", 990999, true)]
            : [new("pilot", 990999, true), new("pilot", 352, true)];
        var query = EmptyDroneFixture.Query(plan, users);
        var plain = query.BeginQualifiedEvaluation(); var explaining = query.BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, plain);
        var mirrored = EveOrdinaryQualification.Consume(plan, explaining);
        Assert.True(result.IsComplete); Assert.True(mirrored.IsComplete);
        var evaluation = plain.CompleteUserEvaluation(true);
        var replay = explaining.CompleteUserExplanation(true);
        Assert.Equal(userWarm ? 2 : 0, evaluation.CompletedRootIndices.Count);
        Assert.Equal(userWarm ? -1 : 0, evaluation.UnsupportedQueryIndex);
        Assert.Equal(userWarm ? StaticQueryStatus.Success : StaticQueryStatus.UnsupportedQueryDepth,
            evaluation.Results[0].Status);
        Assert.Equal(evaluation.Results, replay.Evaluation.Results);
        Assert.Equal(userWarm ? 2 : 0, replay.Reads.Count);
        Assert.Contains(replay.Slots, s => s.Key.Item == "pilot" && s.Key.Attribute == 352);
        if (!userWarm) Assert.DoesNotContain(replay.Slots, s => s.Key.Attribute == 990999);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Suffix_unsupported_keeps_capability_attempt_without_invented_actual_read(bool cycle)
    {
        var files = EmptyDroneFixture.Files("natural", new JsonArray());
        EmptyDroneFixture.Depth(files, 129, cycle: cycle);
        using var fixture = new WeaponFixture(files, MixedTailCases.Input(new("unsupported")));
        var plan = EmptyDroneFixture.Plan(fixture.Plan); var query = EmptyDroneFixture.Query(plan);
        foreach (var explain in new[] { false, true })
        {
            var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, session);
            var error = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
            Assert.Equal(EveOrdinaryQualificationFailureKind.Unsupported, error.Kind);
            Assert.Equal("pilot/352", error.Message); Assert.Same(session.Capability, error.Capability);
            var attempt = Assert.IsType<EveNativeQualificationRead>(error.Attempt);
            Assert.Null(attempt.Slot); Assert.Null(attempt.Value); Assert.Equal(AttributeFault.None, attempt.Fault);
            Assert.Equal(plan.RootPlan.Roots.Count - 3, result.Reads.Count);
            Assert.Equal(result.Reads.Count, attempt.ReadIndex);
            Assert.Equal(plan.RootPlan.Roots.Count - 3, attempt.PlanOrdinal);
            Assert.DoesNotContain(attempt, result.Reads); Assert.Equal(5, result.Resources.Count);
            Assert.Equal(2, result.CompletedWeaponTails.Count);
            if (explain) Assert.Empty(session.CompleteUserExplanation(false).Reads);
            else Assert.Empty(session.CompleteUserEvaluation(false).CompletedRootIndices);
        }
    }

    [Fact]
    public void Real_unit_zero_is_distinct_from_absent_count_unit()
    {
        var files = EmptyDroneFixture.Files("natural", new JsonArray()); EmptyDroneFixture.UnitZero(files);
        using var fixture = new WeaponFixture(files, MixedTailCases.Input(new("unit-zero")));
        var plan = EmptyDroneFixture.Plan(fixture.Plan); var session = EmptyDroneFixture.Query(plan)
            .BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal("EVE_UNIT", result.Failure!.Code); Assert.Equal("pilot/352", result.Failure.Message);
        Assert.Equal(0, result.Failure.Attempt!.Source.Definition.UnitId);
        Assert.NotNull(result.Failure.Attempt.Source.Unit);
        Assert.Equal(plan.RootPlan.Roots.Count - 2, result.Reads.Count);
        Assert.Empty(session.CompleteUserExplanation(false).Reads);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_count_default_is_a_real_read_fault_not_a_business_value_failure(bool explain)
    {
        using var fixture = new WeaponFixture(EmptyDroneFixture.Files("count-missing", new JsonArray()),
            MixedTailCases.Input(new("missing")));
        var plan = EmptyDroneFixture.Plan(fixture.Plan); var query = EmptyDroneFixture.Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal(EveOrdinaryQualificationFailureKind.ReadFault, result.Failure!.Kind);
        Assert.Equal("QUALIFICATION_READ_FAULT", result.Failure.Code);
        var attempt = Assert.IsType<EveNativeQualificationRead>(result.Failure.Attempt);
        Assert.Same(result.Reads[^1], attempt); Assert.Equal(AttributeFault.DefaultMissing, attempt.Fault);
        Assert.NotNull(attempt.Slot); Assert.Null(attempt.Value); Assert.Null(attempt.Source.BaseSource);
        Assert.Equal(plan.RootPlan.Roots.Count - 2, result.Reads.Count);
        Assert.Equal(5, result.Resources.Count); Assert.Equal(2, result.CompletedWeaponTails.Count);
        if (explain) Assert.Empty(session.CompleteUserExplanation(false).Reads);
        else Assert.Empty(session.CompleteUserEvaluation(false).CompletedRootIndices);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Suffix_value_failure_preserves_prior_warnings_diagnostics_and_all_tails(bool explain)
    {
        using var fixture = new WeaponFixture(EmptyDroneFixture.Files("suffix-with-context", new JsonArray()),
            MixedTailCases.Input(new("context")));
        var plan = EmptyDroneFixture.Plan(fixture.Plan); var query = EmptyDroneFixture.Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal("EVE_DRONE_COUNT", result.Failure!.Code);
        Assert.Contains(result.Diagnostics, d => d.Code == "SLOT_UNAVAILABLE");
        Assert.Contains(result.Warnings, d => d.Code == "RESOURCE_EXCEEDED" && d.Details!.ResourceId == "cpu");
        Assert.Equal(2, result.CompletedWeaponChecks.Count); Assert.Single(result.CompletedMissileFlights);
        Assert.Equal(2, result.CompletedWeaponTails.Count); Assert.Equal(5, result.Resources.Count);
        Assert.Null(result.Failure.Attempt); Assert.Null(result.Failure.ReadIndex);
        if (explain) Assert.Empty(session.CompleteUserExplanation(false).Reads);
        else Assert.Empty(session.CompleteUserEvaluation(false).CompletedRootIndices);
    }
}
