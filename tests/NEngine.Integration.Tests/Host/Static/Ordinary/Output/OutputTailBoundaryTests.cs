using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

public sealed class OutputTailBoundaryTests
{
    [Theory]
    [InlineData("fault", false)] [InlineData("fault", true)]
    [InlineData("cycle", false)] [InlineData("cycle", true)]
    [InlineData("depth", false)] [InlineData("depth", true)]
    public void Candidate_tail_inventory_never_becomes_an_unselected_read_or_sparse_slot(string kind, bool selected)
    {
        var files = WeaponTailFixture.Files();
        WeaponTailFixture.SelectorEffect(files, selected ? 2 : 1, selected ? 1 : 0.9);
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        definitions.Single(r => r["_key"]!.GetValue<int>() == 38)["minAttributeID"] = kind == "cycle" ? 38 : 990010;
        if (kind == "fault") definitions.Add(InstanceFixture.Attribute(990010));
        if (kind == "depth") for (var i = 0; i < 128; i++)
        {
            var row = InstanceFixture.Attribute(990010 + i); row["defaultValue"] = 1;
            if (i < 127) row["minAttributeID"] = 990011 + i;
            definitions.Add(row);
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray()); files.Seal();
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request()));
        OutputModelAssertions.Check(run); var result = run.Value.Qualification!;
        if (selected)
        {
            Assert.False(result.IsComplete); Assert.Single(result.CompletedWeaponChecks);
            Assert.Empty(result.CompletedWeaponTails);
            Assert.Equal(kind == "fault" ? EveOrdinaryQualificationFailureKind.ReadFault
                : EveOrdinaryQualificationFailureKind.Unsupported, result.Failure!.Kind);
            var attempt = result.Failure.Attempt!; Assert.Equal(38, attempt.Key.Attribute);
            Assert.Null(attempt.Value);
            Assert.Equal(result.Plan.TailPlan!.Pairs[0].RootOffset + 1, attempt.PlanOrdinal);
            if (kind == "fault") { Assert.NotNull(attempt.Slot); Assert.Same(result.Reads[^1], attempt); }
            else { Assert.Null(attempt.Slot); Assert.DoesNotContain(attempt, result.Reads); }
            Assert.Empty(run.Explanation.Explanation!.Reads);
        }
        else
        {
            Assert.True(result.IsComplete); Assert.Equal(2, result.CompletedWeaponTails.Count);
            Assert.Equal(result.Plan.RootPlan.Roots.Count - 6, result.Reads.Count);
            Assert.Contains(result.Reads, r => r.ReadIndex != r.PlanOrdinal);
            Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 38 or 161 or 1795);
            Assert.DoesNotContain(run.Explanation.Explanation!.Slots, s => s.Key.Attribute is 38 or 161 or 1795
                || s.Key.Attribute >= 990010);
        }
    }

    [Theory]
    [InlineData(56, 0)] [InlineData(38, 1)] [InlineData(161, 2)] [InlineData(1795, 3)]
    public void Immediate_unit_failure_keeps_original_attempt_and_stops_before_later_pair(int attribute, int index)
    {
        var files = WeaponTailFixture.Files(capacity: 0); WeaponSourceFixture.Unit(files, attribute, 107); files.Seal();
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request()));
        OutputModelAssertions.Check(run); var result = run.Value.Qualification!; var failure = result.Failure!;
        Assert.Equal(EveOrdinaryQualificationFailureKind.Unit, failure.Kind); Assert.Equal("EVE_UNIT", failure.Code);
        Assert.Equal(result.Plan.TailPlan!.Pairs[0].RootOffset + index, failure.ReadIndex);
        Assert.Same(result.Reads[^1], failure.Attempt); Assert.Null(failure.ReloadContext);
        Assert.Equal(attribute, failure.Attempt!.Key.Attribute); Assert.Single(result.CompletedWeaponChecks);
        Assert.Empty(result.CompletedWeaponTails); Assert.Empty(run.Explanation.Explanation!.Reads);
    }

    [Theory]
    [InlineData("unverified")] [InlineData("missing-capacity")] [InlineData("missing-volume")]
    public void Nonfatal_preconditions_preserve_no_tail_candidates_or_actual_reads(string kind)
    {
        var files = WeaponTailFixture.Files();
        if (kind == "unverified") ApplicationFixture.Group(files, 20, 20, 7);
        else WeaponSourceFixture.DropValue(files, kind == "missing-capacity" ? 20 : 30,
            kind == "missing-capacity" ? 38 : 161);
        files.Seal(); var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request()));
        OutputModelAssertions.Check(run); var result = run.Value.Qualification!;
        Assert.True(result.IsComplete); Assert.Empty(result.Plan.RootPlan.ReloadSpans);
        Assert.All(result.CompletedWeaponTails, t =>
        {
            Assert.Null(t.Reload); Assert.Empty(t.Reads); Assert.Empty(t.TailPlan.Roots);
            Assert.Equal(kind == "unverified" ? "TURRET_CHARGE_CONSUMPTION_UNVERIFIED"
                : "EXPLICIT_VOLUME_REQUIRED", t.Reason);
        });
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Partial_success_retains_prior_tail_current_final_flight_resource_and_warning(bool missile)
    {
        var files = WeaponTailFixture.Files(missile: missile); var request = WeaponTailFixture.Request();
        WeaponTailFixture.SecondModule(files, request);
        NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 21, 38, 0);
        NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 10, 48, 0);
        NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 10, 49, 2);
        NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 10, 14, 1);
        files.Seal(); var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(request));
        OutputModelAssertions.Check(run); var result = run.Value.Qualification!;
        Assert.Equal("EVE_RELOAD_VOLUME", result.Failure!.Code); Assert.Equal(2, result.CompletedWeaponChecks.Count);
        Assert.Equal(missile ? 2 : 0, result.CompletedMissileFlights.Count); Assert.Single(result.CompletedWeaponTails);
        Assert.Same(result.CompletedWeaponChecks[1], result.Failure.ReloadContext!.Final);
        Assert.Contains(result.Warnings, w => w.Code == "RESOURCE_EXCEEDED");
        Assert.Equal("SLOT_UNAVAILABLE", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(5, result.Resources.Count); Assert.Empty(run.Explanation.Explanation!.Reads);
    }
}
