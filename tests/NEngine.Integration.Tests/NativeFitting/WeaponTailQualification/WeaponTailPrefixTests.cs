using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;

public sealed class WeaponTailPrefixTests
{
    [Theory]
    [InlineData("fault", false)] [InlineData("fault", true)]
    [InlineData("cycle", false)] [InlineData("cycle", true)]
    [InlineData("depth", false)] [InlineData("depth", true)]
    public void Unselected_tail_never_attempts_exclusive_bad_roots_but_selected_tail_stops_next_pair(
        string kind, bool selected)
    {
        var files = WeaponTailFixture.Files();
        WeaponTailFixture.SelectorEffect(files, selected ? 2 : 1, selected ? 1 : 0.9);
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        var capacity = definitions.Single(r => r["_key"]!.GetValue<int>() == 38);
        var bound = kind == "cycle" ? 38 : 990010;
        capacity["minAttributeID"] = bound;
        if (kind == "fault") definitions.Add(InstanceFixture.Attribute(bound));
        if (kind == "depth")
            for (var i = 0; i < 128; i++)
            {
                var row = InstanceFixture.Attribute(bound + i); row["defaultValue"] = 1;
                if (i < 127) row["minAttributeID"] = bound + i + 1;
                definitions.Add(row);
            }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); WeaponTailAssertions.Layout(plan);
        var query = Query(plan); var session = query.BeginQualifiedExplanation();
        Assert.Equal(0, ConditionalFixture.State(session).RecomputeCount);
        var result = EveOrdinaryQualification.Consume(plan, session);
        WeaponTailAssertions.Actual(result);
        if (selected)
        {
            Assert.False(result.IsComplete); Assert.Single(result.CompletedWeaponChecks);
            Assert.Empty(result.CompletedWeaponTails);
            var failure = result.Failure!; Assert.Equal(plan.TailPlan!.Pairs[0].RootOffset + 1, failure.ReadIndex);
            Assert.Equal(plan.TailPlan.Pairs[0].RootOffset + 1, failure.Attempt!.PlanOrdinal);
            Assert.Equal(38, failure.Attempt.Key.Attribute);
            Assert.Same(plan.WeaponPlan!.Pairs[0], failure.WeaponContext!.PairPlan);
            Assert.Equal(kind == "fault" ? EveOrdinaryQualificationFailureKind.ReadFault
                : EveOrdinaryQualificationFailureKind.Unsupported, failure.Kind);
            Assert.Equal(kind == "fault" ? AttributeFault.DefaultMissing : AttributeFault.None, failure.Attempt.Fault);
            Assert.DoesNotContain(result.Reads, r => r.Key.Item == "module.a.gun.3" && r.Key.Attribute == 51);
        }
        else
        {
            Assert.True(result.IsComplete); Assert.Equal(2, result.CompletedWeaponTails.Count);
            Assert.All(result.CompletedWeaponTails, t => Assert.Single(t.Reads));
            Assert.Equal(plan.RootPlan.Roots.Count - 6, result.Reads.Count);
            var second = result.CompletedWeaponChecks[1].Reads[0];
            Assert.Equal(second.ReadIndex + 3, second.PlanOrdinal); Assert.Null(session.Capability);
            Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 38 or 161 or 1795);
        }
        var replay = session.CompleteUserExplanation(result.PermitsUserReads);
        Assert.DoesNotContain(replay.Slots, s => s.Key.Attribute == 1795 || s.Key.Attribute == 161);
        if (!selected) Assert.DoesNotContain(replay.Slots, s => s.Key.Attribute == 38 || s.Key.Attribute >= 990010);
        if (selected) Assert.Empty(replay.Reads);
        FinalWeaponAssertions.Sources(result, query, null, replay);
    }

    [Theory]
    [InlineData(56, 0)] [InlineData(38, 1)] [InlineData(161, 2)] [InlineData(1795, 3)]
    public void Every_tail_unit_is_immediate_and_duration_unit_precedes_invalid_capacity(int attribute, int index)
    {
        var files = WeaponTailFixture.Files(capacity: 0);
        WeaponSourceFixture.Unit(files, attribute, 107);
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); var session = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        var failure = result.Failure!;
        Assert.Equal(EveOrdinaryQualificationFailureKind.Unit, failure.Kind); Assert.Equal("EVE_UNIT", failure.Code);
        Assert.Equal(plan.TailPlan!.Pairs[0].RootOffset + index, failure.ReadIndex);
        Assert.Equal(attribute, failure.Attempt!.Key.Attribute);
        Assert.Same(result.Reads[^1], failure.Attempt); Assert.Null(failure.ReloadContext);
        Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedWeaponTails);
        Assert.Equal(plan.TailPlan.Pairs[0].RootOffset + index + 1, result.Reads.Count);
        Assert.DoesNotContain(result.Reads, r => r.Key.Item == "module.a.gun.3" && r.Key.Attribute == 51);
        Assert.Empty(session.CompleteUserEvaluation(false).CompletedRootIndices);
    }

    [Theory]
    [InlineData("unverified")] [InlineData("missing-capacity")] [InlineData("missing-volume")]
    public void Static_nonfatal_reason_generates_no_selector_or_tail_and_keeps_v1_identity(string kind)
    {
        var files = WeaponTailFixture.Files();
        if (kind == "unverified") ApplicationFixture.Group(files, 20, 20, 7);
        else WeaponSourceFixture.DropValue(files, kind == "missing-capacity" ? 20 : 30,
            kind == "missing-capacity" ? 38 : 161);
        WeaponSourceFixture.DropValue(files, 20, 56); WeaponSourceFixture.DropValue(files, 20, 1795);
        WeaponSourceFixture.DropDefinition(files, 56); WeaponSourceFixture.DropDefinition(files, 1795);
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); WeaponTailAssertions.Layout(plan);
        Assert.Empty(plan.RootPlan.ReloadSpans);
        Assert.All(plan.TailPlan!.Pairs, p => Assert.Empty(p.Roots));
        var old = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(
            plan.Application, plan.WeaponPlan!.ChargeValidation).Plan!;
        Assert.Equal(old.RootPlan.RootPlanSha256, plan.RootPlan.RootPlanSha256);
        var query = Query(plan); var session = query.BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, session); Assert.True(result.IsComplete);
        Assert.All(result.CompletedWeaponTails, tail =>
        {
            Assert.Null(tail.Reload); Assert.Empty(tail.Reads);
            Assert.Equal(kind == "unverified" ? "TURRET_CHARGE_CONSUMPTION_UNVERIFIED"
                : "EXPLICIT_VOLUME_REQUIRED", tail.Reason);
            Assert.Equal(1, tail.NominalDps);
        });
        Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 56 or 38 or 161 or 1795);
        var explanation = session.CompleteUserExplanation(true);
        Assert.DoesNotContain(explanation.Slots, s => s.Key.Attribute is 56 or 38 or 161 or 1795);
    }

    [Fact]
    public void Outside_scope_fails_at_this_pair_after_final_without_inventing_crystal()
    {
        var files = WeaponTailFixture.Files(); ApplicationFixture.Group(files, 20, 53, 7);
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); Assert.Empty(plan.RootPlan.ReloadSpans);
        var session = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedWeaponTails);
        Assert.Equal("WEAPON_RELOAD_OUTSIDE_SCOPE", result.Failure!.Code);
        Assert.Null(result.Failure.ReloadContext); Assert.Null(plan.TailPlan!.Pairs[0].Precondition.Reason);
        Assert.Equal(plan.WeaponPlan!.Pairs[0].RootOffset + 13, result.Reads.Count);
        Assert.Empty(session.CompleteUserEvaluation(false).CompletedRootIndices);
    }
}
