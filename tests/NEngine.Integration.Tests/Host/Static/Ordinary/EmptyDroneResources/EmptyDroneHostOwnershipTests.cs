using NEngine.Admission.Static;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;

public sealed class EmptyDroneHostOwnershipTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Two_sessions_on_original_host_query_interleave_without_mutating_closed_host_results(bool explain)
    {
        var mixed = MixedTailCases.All.Single(c => c.Id == "final56-skip-raw1");
        using var fixture = new WeaponFixture(MixedTailCases.Files(mixed, []), MixedTailCases.Input(mixed));
        var run = EmptyDroneHostChecks.Run(new(fixture.Data), MixedTailCases.Input(mixed));
        var host = explain ? run.Explanation.Qualification! : run.Value.Qualification!;
        var query = explain ? run.Explanation.GraphAdmission!.Query! : run.Value.GraphAdmission!.Query!;
        var saved = host.Reads.ToArray();
        var first = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var second = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var one = EveOrdinaryQualification.Consume(host.Plan, first);
        Assert.Empty(second.Reads);
        var two = EveOrdinaryQualification.Consume(host.Plan, second);
        Assert.Same(host.Plan, one.Plan); Assert.Same(host.Plan, two.Plan);
        Assert.Equal(saved, host.Reads); Assert.NotSame(one.Reads, two.Reads);
        Assert.Equal(host.Reads.Select(r => (r.Key, r.ValueBits, r.ReadIndex, r.PlanOrdinal)),
            one.Reads.Select(r => (r.Key, r.ValueBits, r.ReadIndex, r.PlanOrdinal)));
        EmptyDroneHostChecks.Suffix(one, 3); EmptyDroneHostChecks.Suffix(two, 3);
        if (explain)
        {
            var replay = first.CompleteUserExplanation(one.PermitsUserReads);
            Assert.Same(replay, first.CompleteUserExplanation(one.PermitsUserReads));
            second.CompleteUserExplanation(two.PermitsUserReads);
            ServiceAssertions.Evaluation(run.Explanation.Explanation!.Evaluation, replay.Evaluation);
        }
        else
        {
            var value = first.CompleteUserEvaluation(one.PermitsUserReads);
            Assert.Same(value, first.CompleteUserEvaluation(one.PermitsUserReads));
            second.CompleteUserEvaluation(two.PermitsUserReads);
            ServiceAssertions.Evaluation(run.Value.Evaluation!, value);
        }
        Assert.Throws<InvalidOperationException>(() => first.ReadNextQualificationRoot());
        Assert.Equal(saved, host.Reads); OutputModelAssertions.Check(run);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Qualification_128_and_independent_user_129_caches_keep_original_indices(bool warm)
    {
        var files = EmptyDroneFixture.Files("natural", []); EmptyDroneFixture.Depth(files, 128, userRoot: true);
        var input = MixedTailCases.Input(new("gun-missile"));
        using var fixture = new WeaponFixture(files, input);
        StaticAttributeQuery[] users = warm ? [new("pilot", 352, true), new("pilot", 990999, true)]
            : [new("pilot", 990999, true), new("pilot", 352, true)];
        var run = EmptyDroneHostChecks.Run(new(fixture.Data), input, users);
        Assert.True(run.Value.Qualification!.IsComplete);
        Assert.Equal(warm ? 2 : 0, run.Value.Evaluation!.CompletedRootIndices.Count);
        Assert.Equal(warm ? -1 : 0, run.Value.Evaluation.UnsupportedQueryIndex);
        Assert.Equal(warm ? StaticQueryStatus.Success : StaticQueryStatus.UnsupportedQueryDepth,
            run.Value.Evaluation.Results[0].Status);
        Assert.Equal(warm ? 2 : 0, run.Explanation.Explanation!.Reads.Count);
        Assert.Contains(run.Explanation.Explanation.Slots, s => s.Key.Item == "pilot" && s.Key.Attribute == 352);
        if (!warm) Assert.DoesNotContain(run.Explanation.Explanation.Slots, s => s.Key.Attribute == 990999);
    }

    [Fact]
    public void Sequential_and_interleaved_real_host_calls_keep_closed_read_only_results_and_independent_bytes()
    {
        var files = EmptyDroneFixture.Files("negative-zero", []);
        var input = MixedTailCases.Input(new("gun-missile"));
        using var fixture = new WeaponFixture(files, input);
        var service = new EveNativeStaticService(fixture.Data);
        var first = EmptyDroneHostChecks.Run(service, input);
        var reads = first.Value.Qualification!.Reads.ToArray();
        var rows = first.Value.Qualification.Resources.ToArray();
        var slots = first.Explanation.Explanation!.Slots.ToArray();
        var events = first.Explanation.Explanation.Events.ToArray();
        var bytes = EveOrdinaryStaticOutput.Serialize(first.Value);
        var original = bytes.ToArray();
        var rejected = service.EvaluateOrdinary(System.Text.Encoding.UTF8.GetBytes("{}"), EmptyDroneHostChecks.Users);
        Assert.Equal(EveNativeStaticState.InstanceRejected, rejected.State);
        var second = EmptyDroneHostChecks.Run(service, input);
        Assert.NotSame(first.Value.InstanceAdmission.Plan, second.Value.InstanceAdmission.Plan);
        Assert.NotSame(first.Value.GraphAdmission!.Query, second.Value.GraphAdmission!.Query);
        Assert.NotSame(first.Value.Qualification.Plan, second.Value.Qualification!.Plan);
        Assert.Equal(reads, first.Value.Qualification.Reads); Assert.Equal(rows, first.Value.Qualification.Resources);
        Assert.Equal(slots, first.Explanation.Explanation.Slots);
        Assert.Equal(events, first.Explanation.Explanation.Events);
        Assert.Equal(original, EveOrdinaryStaticOutput.Serialize(second.Value));
        Array.Fill(bytes, (byte)0);
        Assert.Equal(original, EveOrdinaryStaticOutput.Serialize(first.Value));
        OutputModelAssertions.Check(first);
        foreach (var source in first.Value.Qualification.Resources.Skip(3).Take(3).SelectMany(r => r.Sources))
        {
            if (source.Key.Attribute == 1271) continue;
            var user = first.Value.Evaluation!.Results.Single(r => r.Query.ItemId == source.Key.Item
                && r.Query.AttributeId == source.Key.Attribute);
            var explained = first.Explanation.Qualification!.Reads[source.ReadIndex];
            Assert.Equal(source.Key, explained.Key);
            var userRead = first.Explanation.Explanation.Reads.Single(r => r.Key == source.Key);
            Assert.Equal(explained.Slot, userRead.Slot); Assert.Equal(source.ValueBits, user.ValueBits);
            Assert.Same(source.Source.Item, user.Item); Assert.Same(source.Source.Definition, user.Definition);
        }
    }
}
