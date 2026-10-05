using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;

public sealed class EmptyDroneResourceQualificationTests
{
    [Theory]
    [InlineData("natural")]
    [InlineData("count-negative")]
    [InlineData("count-fraction")]
    [InlineData("bay-negative")]
    [InlineData("bay-unit")]
    [InlineData("bandwidth-negative")]
    [InlineData("bandwidth-unit")]
    [InlineData("bay-negative-bandwidth-unit")]
    [InlineData("count-unit")]
    [InlineData("count-negative-bay-unit")]
    [InlineData("nonzero")]
    [InlineData("negative-zero")]
    [InlineData("int-max")]
    [InlineData("int-max-plus-one")]
    [InlineData("large-integer")]
    [InlineData("max-fraction")]
    public void Frozen_dual_public_entrances_precede_both_session_modes(string name)
    {
        var changes = new JsonArray();
        var files = EmptyDroneFixture.Files(name, changes);
        var input = MixedTailCases.Input(new("gun-missile"));
        Assert.Equal("40f332eacb199af6147dc16332aadb93b8626d4a3ee762ba9f96158b01c64bad",
            StaticDataFixture.Hash(input));
        using var fixture = new WeaponFixture(files, input);
        // Actual frozen entrances establish success/rejection before the new consumer runs.
        var observed = EmptyDroneObservation.Observe(fixture, files, input, changes, name);
        var postSuffixOverflow = name is "int-max-plus-one" or "large-integer";
        if (postSuffixOverflow)
        {
            Assert.Null(observed.Analysis); Assert.Null(observed.Compile);
            Assert.Equal("System.OverflowException", observed.AnalyzeFailure!.Type);
            Assert.Equal(observed.AnalyzeFailure.Type, observed.CompileFailure!.Type);
            Assert.Equal(observed.AnalyzeFailure.Message, observed.CompileFailure.Message);
            Assert.Null(observed.AnalyzeFailure.Code); Assert.Null(observed.CompileFailure.Code);
            Assert.Null(observed.AnalyzeFailure.Details); Assert.Null(observed.AnalyzeFailure.Issues);
            Assert.Null(observed.CompileFailure.Details); Assert.Null(observed.CompileFailure.Issues);
            Assert.Contains("EveFitting", observed.AnalyzeFailure.Exception);
        }
        var plan = EmptyDroneFixture.Plan(fixture.Plan);
        var oldPlan = EmptyDroneFixture.Plan(fixture.Plan, suffix: false);
        Assert.Equal(oldPlan.RootPlan.Roots, plan.RootPlan.Roots.Take(oldPlan.RootPlan.Roots.Count));
        Assert.Equal(oldPlan.RootPlan.ReloadSpans, plan.RootPlan.ReloadSpans);
        Assert.Equal(new[] { new EveNativeQualificationRoot("pilot", 352), new("ship", 283), new("ship", 1271) },
            plan.RootPlan.Roots.TakeLast(3));
        var query = EmptyDroneFixture.Query(plan);
        EveOrdinaryQualificationResult? first = null;
        foreach (var explain in new[] { false, true })
        {
            var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            Assert.Empty(session.Reads);
            var result = EveOrdinaryQualification.Consume(plan, session);
            Assert.False(session.IsCompleted); Assert.Equal(5, (int)result.Scope);
            Assert.Equal(2, result.CompletedWeaponChecks.Count);
            Assert.Single(result.CompletedMissileFlights); Assert.Equal(2, result.CompletedWeaponTails.Count);
            Assert.Empty(result.Diagnostics); Assert.Empty(result.Warnings);
            Assert.All(result.Reads, r => Assert.Same(session.Reads[r.ReadIndex], r));
            Sources(result, fixture);
            if (observed.Analysis is { } analysis)
            {
                Assert.Null(observed.AnalyzeFailure); Assert.Null(observed.CompileFailure);
                Assert.NotNull(observed.Compile); Assert.True(result.PermitsUserReads);
                Assert.Equal(analysis.Resources.Count, result.Resources.Count);
                for (var i = 0; i < result.Resources.Count; i++)
                {
                    var original = analysis.Resources[i]; var row = result.Resources[i];
                    Assert.Equal(original.Id, row.Id); Assert.Equal(original.Unit, row.Unit);
                    StaticDataFixture.Bits(original.Used, row.Used);
                    StaticDataFixture.Bits(original.Capacity, row.Capacity);
                    StaticDataFixture.Bits(original.Remaining, row.Remaining);
                    Assert.Equal(original.WithinCapacity, row.WithinCapacity);
                }
                Assert.Equal(new[] { "cpu", "powergrid", "calibration", "droneBay", "droneBandwidth",
                    "activeDrones", "launcherHardpoints", "turretHardpoints" }, result.Resources.Select(r => r.Id));
                Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
            }
            else if (postSuffixOverflow)
            {
                Assert.True(result.IsComplete); Assert.True(result.PermitsUserReads);
                Assert.Equal(8, result.Resources.Count); Assert.True(result.Resources[5].Capacity > int.MaxValue);
                // Frozen 923 checked conversion is later than the 913-920 suffix; do not move it here.
                Assert.DoesNotContain(result.Reads, r => r.Key.Attribute == 458);
            }
            else
            {
                Assert.Null(observed.Compile);
                var expected = Assert.IsType<EmptyDroneFailure>(observed.AnalyzeFailure);
                var compiledFailure = Assert.IsType<EmptyDroneFailure>(observed.CompileFailure);
                Assert.Equal(expected.Code, compiledFailure.Code);
                Assert.Equal(expected.Message, compiledFailure.Message);
                Assert.Null(expected.Details); Assert.Null(expected.Issues);
                Assert.Null(compiledFailure.Details); Assert.Null(compiledFailure.Issues);
                var failure = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
                Assert.Equal(expected.Code, failure.Code); Assert.Equal(expected.Message, failure.Message);
                Assert.Null(failure.Details); Assert.Null(failure.Issues); Assert.False(result.PermitsUserReads);
                Assert.Null(failure.WeaponContext); Assert.Null(failure.ReloadContext);
                var suffixReads = result.Reads.Skip(oldPlan.RootPlan.Roots.Count).ToArray();
                var reads = name.StartsWith("count-", StringComparison.Ordinal) || name == "max-fraction" ? 1
                    : name == "bay-unit" ? 2 : 3;
                Assert.Equal(reads, suffixReads.Length);
                Assert.Equal(name == "bandwidth-negative" ? 6 : 5, result.Resources.Count);
                Assert.Equal("cpu", result.Resources[0].Id); Assert.Equal("calibration", result.Resources[2].Id);
                if (name == "bandwidth-negative") Assert.Equal("droneBay", result.Resources[3].Id);
                Assert.Equal("turretHardpoints", result.Resources[^1].Id);
                if (failure.Code == "EVE_UNIT") Assert.Same(suffixReads[^1], failure.Attempt);
                else { Assert.Null(failure.Attempt); Assert.Null(failure.ReadIndex); }
            }
            var replay = explain ? session.CompleteUserExplanation(result.PermitsUserReads) : null;
            var evaluation = replay?.Evaluation ?? session.CompleteUserEvaluation(result.PermitsUserReads);
            Assert.Equal(result.Reads, evaluation.Qualification!.Reads);
            Assert.Equal(result.PermitsUserReads ? 2 : 0, evaluation.CompletedRootIndices.Count);
            Assert.Equal(-1, evaluation.FirstFaultIndex);
            if (!result.PermitsUserReads)
                Assert.All(evaluation.Results, r =>
                    Assert.Equal(NEngine.Admission.Static.StaticQueryStatus.NotEvaluated, r.Status));
            if (!result.PermitsUserReads && replay is not null) Assert.Empty(replay.Reads);
            EmptyDroneObservation.Save(observed.Directory, explain ? "explained.json" : "evaluated.json",
                new { result.Scope, result.Failure, result.Diagnostics, result.Warnings, result.Resources, result.Reads,
                    result.CompletedWeaponChecks, result.CompletedMissileFlights, result.CompletedWeaponTails,
                    evaluation.Results, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex, evaluation.Qualification,
                    Events = replay?.Events, Slots = replay?.Slots, UserReads = replay?.Reads });
            if (first is not null)
            {
                Assert.Equal(first.Reads.Select(r => r.ValueBits), result.Reads.Select(r => r.ValueBits));
                Assert.Equal(first.Reads.Select(r => r.PlanOrdinal), result.Reads.Select(r => r.PlanOrdinal));
                Assert.Equal(first.Resources.Select(r => r.Id), result.Resources.Select(r => r.Id));
                Assert.Equal(first.Resources.Select(r => BitConverter.DoubleToInt64Bits(r.Capacity)),
                    result.Resources.Select(r => BitConverter.DoubleToInt64Bits(r.Capacity)));
            }
            first = result;
        }
    }

    internal static void Sources(EveOrdinaryQualificationResult result, WeaponFixture fixture)
    {
        foreach (var read in result.Reads)
        {
            Assert.Same(fixture.Plan.Instances.Single(i => i.Id == read.Key.Item), read.Source.Item);
            Assert.Same(fixture.Plan.Definitions.Single(d => d.Record.Id == read.Key.Attribute),
                read.Source.Definition);
            if (read.Source.Item.Attributes.TryGetValue(read.Key.Attribute, out var explicitValue))
            {
                Assert.Same(explicitValue, read.Source.ExplicitValue);
                Assert.Same(explicitValue.Source, read.Source.BaseSource);
            }
            else Assert.Same(read.Source.Definition.Record, read.Source.BaseSource);
            Assert.NotEmpty(read.Source.BaseSource!.Sources);
        }
        foreach (var row in result.Resources.Skip(3)
            .Where(r => r.Id is "droneBay" or "droneBandwidth" or "activeDrones"))
        {
            var read = Assert.Single(row.Sources);
            Assert.Same(result.Reads[read.ReadIndex], read);
            Assert.Equal(0L, BitConverter.DoubleToInt64Bits(row.Used));
            StaticDataFixture.Bits(read.Value, row.Capacity);
        }
    }
}
