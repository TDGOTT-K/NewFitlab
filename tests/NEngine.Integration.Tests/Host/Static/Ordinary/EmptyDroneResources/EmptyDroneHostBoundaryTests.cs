using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Dogma;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;

public sealed class EmptyDroneHostBoundaryTests
{
    [Theory]
    [InlineData("count-negative")] [InlineData("count-fraction")] [InlineData("count-unit")]
    [InlineData("bay-negative")] [InlineData("bandwidth-negative")]
    [InlineData("bay-unit")] [InlineData("bandwidth-unit")]
    [InlineData("bay-negative-bandwidth-unit")] [InlineData("count-negative-bay-unit")]
    [InlineData("nonzero")] [InlineData("negative-zero")]
    public void Measured_controls_preserve_four_frozen_error_fields_and_actual_partial_prefix(string name)
    {
        var changes = new JsonArray(); var files = EmptyDroneFixture.Files(name, changes);
        var input = MixedTailCases.Input(new("gun-missile"));
        using var fixture = new WeaponFixture(files, input);
        var observed = EmptyDroneObservation.Observe(fixture, files, input, changes, "T173-" + name);
        var run = EmptyDroneHostChecks.Run(new(fixture.Data), input);
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            Assert.Equal(2, result.CompletedWeaponChecks.Count); Assert.Single(result.CompletedMissileFlights);
            Assert.Equal(2, result.CompletedWeaponTails.Count);
            Assert.Empty(result.Diagnostics); Assert.Empty(result.Warnings);
            if (observed.Analysis is { } analysis)
            {
                Assert.NotNull(observed.Compile); Assert.Null(observed.AnalyzeFailure);
                Assert.Null(observed.CompileFailure); Assert.True(result.PermitsUserReads);
                Assert.Equal(analysis.Resources.Count, result.Resources.Count);
                for (var i = 0; i < analysis.Resources.Count; i++)
                {
                    var expected = analysis.Resources[i]; var row = result.Resources[i];
                    Assert.Equal(expected.Id, row.Id); Assert.Equal(expected.Unit, row.Unit);
                    StaticDataFixture.Bits(expected.Used, row.Used);
                    StaticDataFixture.Bits(expected.Capacity, row.Capacity);
                    StaticDataFixture.Bits(expected.Remaining, row.Remaining);
                    Assert.Equal(expected.WithinCapacity, row.WithinCapacity);
                }
                EmptyDroneHostChecks.Suffix(result);
                if (name == "negative-zero")
                    Assert.All(result.Reads.TakeLast(6).Take(3), r => Assert.Equal(long.MinValue, r.ValueBits));
                continue;
            }
            Assert.Null(observed.Compile); Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
            var failure = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
            foreach (var expected in new[] { observed.AnalyzeFailure!, observed.CompileFailure! })
            {
                Assert.Equal(expected.Code, failure.Code); Assert.Equal(expected.Message, failure.Message);
                Assert.Null(expected.Details); Assert.Null(expected.Issues);
                Assert.Null(failure.Details); Assert.Null(failure.Issues);
            }
            Assert.Null(failure.WeaponContext); Assert.Null(failure.ReloadContext);
            var suffixCount = name.StartsWith("count-", StringComparison.Ordinal) ? 1 : name == "bay-unit" ? 2 : 3;
            Assert.Equal(result.Plan.RootPlan.Roots.Count - 6 + suffixCount, result.Reads.Count);
            Assert.Equal(name == "bandwidth-negative"
                ? new[] { "cpu", "powergrid", "calibration", "droneBay", "launcherHardpoints", "turretHardpoints" }
                : ["cpu", "powergrid", "calibration", "launcherHardpoints", "turretHardpoints"],
                result.Resources.Select(r => r.Id));
            if (failure.Code == "EVE_UNIT")
            {
                Assert.Same(result.Reads[^1], failure.Attempt);
                Assert.Equal(result.Reads.Count - 1, failure.ReadIndex);
                Assert.Equal(AttributeFault.None, failure.Attempt!.Fault);
            }
            else { Assert.Null(failure.Attempt); Assert.Null(failure.ReadIndex); }
        }
    }

    [Theory]
    [InlineData("unsupported")] [InlineData("cycle")] [InlineData("missing")] [InlineData("unit0")]
    public void Unsupported_attempt_real_read_fault_and_unit_zero_keep_distinct_histories(string kind)
    {
        var files = EmptyDroneFixture.Files(kind == "missing" ? "count-missing" : "natural", []);
        if (kind is "unsupported" or "cycle")
            EmptyDroneFixture.Depth(files, kind == "cycle" ? 2 : 129, cycle: kind == "cycle");
        if (kind == "unit0") EmptyDroneFixture.UnitZero(files);
        var input = MixedTailCases.Input(new("gun-missile"));
        using var fixture = new WeaponFixture(files, input);
        var run = EmptyDroneHostChecks.Run(new(fixture.Data), input,
            [new("ship", 49), new("ship", 48)]);
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            Assert.Equal(5, result.Resources.Count); Assert.Equal(2, result.CompletedWeaponTails.Count);
            var failure = result.Failure!; var attempt = Assert.IsType<EveNativeQualificationRead>(failure.Attempt);
            Assert.Equal("pilot", attempt.Key.Item); Assert.Equal(352, attempt.Key.Attribute);
            Assert.Null(failure.Details); Assert.Null(failure.Issues);
            if (kind is "unsupported" or "cycle")
            {
                Assert.Equal(EveOrdinaryQualificationFailureKind.Unsupported, failure.Kind);
                Assert.Equal(kind == "cycle" ? GraphError.UnsupportedCycle : GraphError.UnsupportedQueryDepth,
                    failure.Capability!.Error);
                Assert.Null(attempt.Slot); Assert.Null(attempt.Value); Assert.Equal(AttributeFault.None, attempt.Fault);
                Assert.Equal(result.Plan.RootPlan.Roots.Count - 6, result.Reads.Count);
                Assert.Equal(result.Reads.Count, attempt.ReadIndex);
                Assert.Equal(result.Plan.RootPlan.Roots.Count - 6, attempt.PlanOrdinal);
                Assert.DoesNotContain(attempt, result.Reads);
            }
            else
            {
                Assert.Equal(result.Plan.RootPlan.Roots.Count - 5, result.Reads.Count);
                Assert.Same(result.Reads[^1], attempt);
                if (kind == "missing")
                {
                    Assert.Equal(EveOrdinaryQualificationFailureKind.ReadFault, failure.Kind);
                    Assert.Equal(AttributeFault.DefaultMissing, attempt.Fault);
                    Assert.NotNull(attempt.Slot); Assert.Null(attempt.Value); Assert.Null(attempt.Source.BaseSource);
                }
                else
                {
                    Assert.Equal(EveOrdinaryQualificationFailureKind.Unit, failure.Kind);
                    Assert.Equal(0, attempt.Source.Definition.UnitId); Assert.NotNull(attempt.Source.Unit);
                }
            }
        }
    }

    [Fact]
    public void Suffix_value_fault_keeps_prior_diagnostics_warnings_and_all_completed_tails()
    {
        var files = EmptyDroneFixture.Files("suffix-with-context", []);
        var input = MixedTailCases.Input(new("gun-missile"));
        using var fixture = new WeaponFixture(files, input);
        var run = EmptyDroneHostChecks.Run(new(fixture.Data), input);
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            Assert.Equal("EVE_DRONE_COUNT", result.Failure!.Code);
            Assert.Contains(result.Diagnostics, d => d.Code == "SLOT_UNAVAILABLE");
            Assert.Contains(result.Warnings, d => d.Code == "RESOURCE_EXCEEDED" && d.Details!.ResourceId == "cpu");
            Assert.Equal(2, result.CompletedWeaponChecks.Count); Assert.Single(result.CompletedMissileFlights);
            Assert.Equal(2, result.CompletedWeaponTails.Count); Assert.Equal(5, result.Resources.Count);
            Assert.Null(result.Failure.Attempt); Assert.Null(result.Failure.ReadIndex);
        }
    }
}
