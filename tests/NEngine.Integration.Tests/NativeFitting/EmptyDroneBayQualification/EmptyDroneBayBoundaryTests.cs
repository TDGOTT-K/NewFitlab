using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;

public sealed class EmptyDroneBayBoundaryTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Tail_and_scope5_failures_mask_bay_and_release_no_users(bool explain)
    {
        foreach (var name in new[] { "tail", "count-negative", "bay-unit", "bandwidth-negative" })
        {
            var mixed = name == "tail" ? new MixedTailCase("first-flight", MissileFirst: true, Flight: 0, Skill: -20)
                : new MixedTailCase("gun-missile");
            var files = EmptyDroneBayFixture.Files(name == "tail" ? "count-negative" : name, mixed);
            var instances = EmptyDroneBayFixture.Instances(files, EmptyDroneBayFixture.Input(mixed));
            var plan = EmptyDroneBayFixture.Plan(instances); var query = EmptyDroneBayFixture.Query(plan);
            var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, session);
            Assert.Null(result.DroneBay); Assert.False(result.PermitsUserReads);
            Assert.Equal(name switch { "tail" => "EVE_MISSILE_FLIGHT", "count-negative" => "EVE_DRONE_COUNT",
                "bay-unit" => "EVE_UNIT", _ => "EVE_DRONE_VALUE" }, result.Failure!.Code);
            Assert.DoesNotContain(result.Reads, r => r.Key.Attribute == 458);
            Assert.Equal(name == "tail" ? 1 : 2, result.CompletedWeaponChecks.Count);
            Assert.Equal(name == "tail" ? 0 : 2, result.CompletedWeaponTails.Count);
            if (name == "tail") Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 352 or 283 or 1271);
            else
            {
                var suffix = result.Reads.Where(r => r.Key.Attribute is 352 or 283 or 1271).ToArray();
                Assert.Equal(name == "count-negative" ? 1 : name == "bay-unit" ? 2 : 3, suffix.Length);
                Assert.Equal(name == "bandwidth-negative" ? 6 : 5, result.Resources.Count);
            }
            EmptyDroneBayFixture.Close(session, explain, false, 0);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Range_rejection_preserves_all_prior_warnings_diagnostics_and_stage_references(bool explain)
    {
        var files = EmptyDroneBayFixture.Files("context-negative");
        var plan = EmptyDroneBayFixture.Plan(EmptyDroneBayFixture.Instances(files));
        var session = explain ? EmptyDroneBayFixture.Query(plan).BeginQualifiedExplanation()
            : EmptyDroneBayFixture.Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal("EVE_DRONE_CONTROL_RANGE", result.Failure!.Code); Assert.Null(result.DroneBay);
        Assert.Contains(result.Diagnostics, d => d.Code == "SLOT_UNAVAILABLE");
        Assert.Contains(result.Warnings, d => d.Code == "RESOURCE_EXCEEDED" && d.Details!.ResourceId == "cpu");
        Assert.Equal(8, result.Resources.Count); Assert.Equal(2, result.CompletedWeaponChecks.Count);
        Assert.Single(result.CompletedMissileFlights); Assert.Equal(2, result.CompletedWeaponTails.Count);
        foreach (var tail in result.CompletedWeaponTails)
            Assert.Same(result.CompletedWeaponChecks.Single(f => ReferenceEquals(f.Pair, tail.Pair)), tail.Final);
        Assert.Equal(458, result.Reads[^1].Key.Attribute);
        EmptyDroneBayFixture.Close(session, explain, false, 0);
    }

    [Theory]
    [InlineData("early-negative")] [InlineData("early-minus-zero")] [InlineData("early-unit")]
    public void Unreachable_final_controls_are_real_early_instance_rejections(string name)
    {
        var files = EmptyDroneBayFixture.Files(name);
        var result = EveFitInstanceAdmission.Compile(EmptyDroneBayFixture.Input(), files.Admit());
        Assert.Null(result.Plan); var error = Assert.IsType<EveFitInstanceError>(result.Error);
        Assert.Equal(EveFitInstanceFailure.DataSource, error.Category);
        Assert.Contains("458", error.Path); Assert.NotNull(error.Source);
        Assert.NotEmpty(error.Source.Sources);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Zero_pairs_append_all_six_roots_on_original_eager_path(bool explain)
    {
        var files = EmptyDroneBayFixture.Files("nonzero"); var input = EmptyDroneBayFixture.Input(empty: true);
        var plan = EmptyDroneBayFixture.Plan(EmptyDroneBayFixture.Instances(files, input));
        Assert.Empty(plan.TailPlan!.Pairs); Assert.Empty(plan.RootPlan.ReloadSpans);
        Assert.Equal(EmptyDroneBayFixture.Suffix, plan.RootPlan.Roots.TakeLast(6));
        var query = EmptyDroneBayFixture.Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.True(result.PermitsUserReads); Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
        Assert.All(result.Reads, r => Assert.Null(r.PlanOrdinal));
        Assert.Empty(result.CompletedWeaponTails); Assert.Empty(result.CompletedWeaponChecks);
        Assert.Equal(5, result.DroneBay!.MaximumActive);
        StaticDataFixture.Bits(12.5, result.DroneBay.CapacityCubicMeters);
        StaticDataFixture.Bits(7.25, result.DroneBay.BandwidthMegabitsPerSecond);
        EmptyDroneBayQualificationTests.BayReferences(result);
        EmptyDroneBayQualificationTests.Sources(result, files, input);
        EmptyDroneBayFixture.Close(session, explain, true, 3);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Scope6_keeps_qualification128_and_independent_user129_cache_boundaries(bool warm)
    {
        var files = EmptyDroneBayFixture.Files(); EmptyDroneFixture.Depth(files, 128, userRoot: true);
        var plan = EmptyDroneBayFixture.Plan(EmptyDroneBayFixture.Instances(files));
        StaticAttributeQuery[] users = warm ? [new("pilot", 352, true), new("pilot", 990999, true)]
            : [new("pilot", 990999, true), new("pilot", 352, true)];
        var query = EmptyDroneBayFixture.Query(plan, users);
        foreach (var explain in new[] { false, true })
        {
            var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, session);
            Assert.True(result.PermitsUserReads); Assert.NotNull(result.DroneBay);
            var value = explain ? session.CompleteUserExplanation(true).Evaluation
                : session.CompleteUserEvaluation(true);
            Assert.Equal(warm ? 2 : 0, value.CompletedRootIndices.Count);
            Assert.Equal(warm ? -1 : 0, value.UnsupportedQueryIndex);
            Assert.Equal(warm ? StaticQueryStatus.Success : StaticQueryStatus.UnsupportedQueryDepth,
                value.Results[0].Status);
        }
    }

    [Theory]
    [InlineData("fault", false)] [InlineData("fault", true)]
    [InlineData("unit", false)] [InlineData("unit", true)]
    [InlineData("depth", false)] [InlineData("depth", true)]
    [InlineData("cycle", false)] [InlineData("cycle", true)]
    public void Synthetic_range_root_uses_actual_fault_unit_or_unsupported_attempt_without_faked_reads(
        string mode, bool explain)
    {
        var files = EmptyDroneBayFixture.Files(); AddBoundaryDefinitions(files, mode);
        var original = EmptyDroneBayFixture.Plan(EmptyDroneBayFixture.Instances(files));
        var plan = EmptyDroneBayFixture.ReplaceRangeRoot(original,
            mode == "unit" ? new("ship", 49) : new("pilot", 990999));
        var query = EmptyDroneBayFixture.Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        var error = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
        Assert.Null(result.DroneBay); Assert.Equal(8, result.Resources.Count);
        Assert.Equal(2, result.CompletedWeaponTails.Count); Assert.False(result.PermitsUserReads);
        var attempt = Assert.IsType<EveNativeQualificationRead>(error.Attempt);
        Assert.Equal(mode == "unit" ? "ship/49" : "pilot/990999", error.Message);
        Assert.Equal(plan.RootPlan.Roots.Count - 3, attempt.PlanOrdinal);
        Assert.Equal(attempt.ReadIndex, error.ReadIndex);
        Assert.Null(error.Details); Assert.Null(error.Issues);
        if (mode is "depth" or "cycle")
        {
            Assert.Equal(EveOrdinaryQualificationFailureKind.Unsupported, error.Kind);
            Assert.Equal("QUALIFICATION_UNSUPPORTED", error.Code); Assert.Same(session.Capability, error.Capability);
            Assert.Null(attempt.Slot); Assert.Null(attempt.Value); Assert.Equal(AttributeFault.None, attempt.Fault);
            Assert.Equal(result.Reads.Count, attempt.ReadIndex); Assert.DoesNotContain(attempt, result.Reads);
            Assert.Equal(plan.RootPlan.Roots.Count - 3, result.Reads.Count);
        }
        else
        {
            Assert.Same(result.Reads[^1], attempt); Assert.NotNull(attempt.Slot);
            Assert.Null(error.Capability); Assert.Equal(plan.RootPlan.Roots.Count - 2, result.Reads.Count);
            if (mode == "fault")
            {
                Assert.Equal(EveOrdinaryQualificationFailureKind.ReadFault, error.Kind);
                Assert.Equal("QUALIFICATION_READ_FAULT", error.Code);
                Assert.Equal(AttributeFault.DefaultMissing, attempt.Fault);
                Assert.Null(attempt.Value); Assert.Null(attempt.Source.BaseSource);
            }
            else
            {
                Assert.Equal(EveOrdinaryQualificationFailureKind.Unit, error.Kind);
                Assert.Equal("EVE_UNIT", error.Code);
                Assert.Equal(106, attempt.Source.Definition.UnitId); Assert.Equal(AttributeFault.None, attempt.Fault);
            }
        }
        EmptyDroneBayFixture.Close(session, explain, false, 0);
    }

    private static void AddBoundaryDefinitions(StaticDataFixture files, string mode)
    {
        var path = StaticDataFixture.MainPath("dogmaAttributes");
        var rows = StaticDataFixture.Lines(files.Content[path]);
        for (var i = 0; i < (mode == "depth" ? 129 : 1); i++)
        {
            var row = new JsonObject { ["_key"] = 990999 + i, ["name"] = "bay-boundary-" + i,
                ["stackable"] = true };
            if (mode is "depth" or "cycle") row["defaultValue"] = 0;
            if (mode == "cycle") row["minAttributeID"] = 990999;
            if (mode == "depth" && i < 128) row["minAttributeID"] = 991000 + i;
            rows.Add(row.ToJsonString());
        }
        files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', rows) + "\n"); EmptyDroneBayFixture.Seal(files);
    }
}
