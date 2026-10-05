using System.Reflection;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightQualification;

public sealed class MissileFlightBindingTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Local_missile_turret_missile_mix_keeps_each_final_then_its_own_optional_flight(bool explain)
    {
        var files = MissileFlightFixture.Files(); var turretFiles = FinalWeaponFixture.Files();
        var turret = ApplicationFixture.Rows(turretFiles, "typeDogma")
            .Single(r => r["_key"]!.GetValue<int>() == 20);
        WeaponSourceFixture.Edit(files, "typeDogma", 21, r =>
        {
            r["dogmaAttributes"] = turret["dogmaAttributes"]!.DeepClone();
            r["dogmaEffects"] = turret["dogmaEffects"]!.DeepClone();
        });
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        if (definitions.All(r => r["_key"]!.GetValue<int>() != 64))
            definitions.Add(InstanceFixture.Attribute(64, 104));
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        var effects = ApplicationFixture.Rows(files, "dogmaEffects");
        effects.Add(ApplicationFixture.Rows(turretFiles, "dogmaEffects")
            .Single(r => r["_key"]!.GetValue<int>() == 34));
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        var request = MissileFlightFixture.Request(); request["items"]![1]!["typeId"] = 21;
        using var f = new EffectFixture(files, request);
        var plan = MissileFlightFixture.Plan(f); MissileFlightFixture.AssertPlan(plan);
        var query = Query(plan); var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.True(result.IsComplete); Assert.Null(result.Failure);
        Assert.Equal(new[] { "z.9", "a.1", "m.10" },
            result.CompletedWeaponChecks.Select(w => w.Installation.InstanceId));
        Assert.Equal(new[] { "z.9", "m.10" },
            result.CompletedMissileFlights.Select(w => w.Installation.InstanceId));
        Assert.Equal(new[] { 8, 13, 8 }, result.CompletedWeaponChecks.Select(w => w.Reads.Count));
        Assert.Equal(plan.WeaponPlan!.Pairs[0].RootOffset + 12, plan.WeaponPlan.Pairs[1].RootOffset);
        Assert.Equal(plan.WeaponPlan.Pairs[1].RootOffset + 13, plan.WeaponPlan.Pairs[2].RootOffset);
        Assert.DoesNotContain(result.Reads.Skip(plan.WeaponPlan.Pairs[1].RootOffset).Take(13),
            r => r.Key.Attribute is 37 or 281 or 9 or 552);
        Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
        if (explain) s.CompleteUserExplanation(result.PermitsUserReads);
        else s.CompleteUserEvaluation(result.PermitsUserReads);
    }

    [Theory]
    [InlineData("all")] [InlineData("mixed")] [InlineData("offline")] [InlineData("unloaded")]
    public void Selection_keeps_original_dotted_input_order_and_turrets_never_read_flight(string mode)
    {
        foreach (var missile in new[] { false, true })
        {
            var files = MissileFlightFixture.Files(missile);
            if (!missile)
            {
                // An unread flight unit/fault/cycle must not obstruct the turret-only qualification.
                WeaponSourceFixture.Unit(files, 37, 115);
                NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification.FinalWeaponFixture
                    .Bound(files, 37, null, cycle: true);
            }
            using var f = new EffectFixture(files, MissileFlightFixture.Request(mode));
            var plan = MissileFlightFixture.Plan(f); MissileFlightFixture.AssertPlan(plan);
            var query = Query(plan);
            foreach (var explain in new[] { false, true })
            {
                var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
                var result = EveOrdinaryQualification.Consume(plan, s);
                Assert.True(result.IsComplete); Assert.Equal(3, (int)result.Scope);
                var ids = mode == "all" ? new[] { "z.9", "a.1", "m.10" } : mode == "mixed" ? ["m.10"] : [];
                Assert.Equal(ids, result.CompletedWeaponChecks.Select(w => w.Installation.InstanceId));
                Assert.Equal(missile ? ids : [], result.CompletedMissileFlights.Select(w => w.Installation.InstanceId));
                Assert.Equal(missile ? ids.Length : 0, plan.FlightPlan!.Pairs.Count);
                if (!missile) Assert.DoesNotContain(result.Reads.Skip(plan.WeaponPlan!.Pairs.FirstOrDefault()
                    ?.RootOffset ?? plan.RootPlan.Roots.Count), r => r.Key.Attribute is 37 or 281 or 9 or 552);
                foreach (var final in result.CompletedWeaponChecks)
                    Assert.Equal(missile ? 8 : 13, final.Reads.Count);
                if (mode == "mixed")
                {
                    var pair = Assert.Single(result.CompletedWeaponChecks).Pair;
                    Assert.Equal(1, pair.PairIndex); Assert.Equal(2, pair.ModuleIndex);
                }
                Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
                if (explain) s.CompleteUserExplanation(result.PermitsUserReads);
                else s.CompleteUserEvaluation(result.PermitsUserReads);
            }
        }
    }

    [Fact]
    public void Flight_planning_keeps_original_admission_binding_and_closed_interleaved_results()
    {
        using var f = new EffectFixture(MissileFlightFixture.Files(), InstanceFixture.BasicRequest());
        var plan = MissileFlightFixture.Plan(f); var charge = plan.WeaponPlan!.ChargeValidation;
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeMissing,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(plan.Application, null!).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeScope,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(plan.Application,
                EveOrdinaryChargeValidation.Validate(f.Plan)).Error!.Category);
        var other = EveFitInstanceAdmission.Compile(
            InstanceFixture.Bytes(InstanceFixture.BasicRequest()), f.Data).Plan!;
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeBinding,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(plan.Application,
                EveOrdinaryChargeValidation.ValidateWithWeaponSources(other)).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ApplicationRejected,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(null!, charge).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.InstallationMissing,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(
                EveOrdinaryEffectApplication.Compile(f.Plan, f.Data), charge).Error!.Category);
        foreach (var type in new[] { typeof(EveOrdinaryMissileFlightPairPlan),
            typeof(EveOrdinaryMissileFlightQualificationPlan), typeof(EveOrdinaryCompletedMissileFlight) })
            Assert.Empty(type.GetConstructors());
        foreach (var arity in new[] { 5, 6 }) Assert.Single(typeof(EveOrdinaryQualificationPlan)
            .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic), c => c.GetParameters().Length == arity);
        foreach (var arity in new[] { 6, 7 }) Assert.Single(typeof(EveOrdinaryQualificationResult)
            .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic), c => c.GetParameters().Length == arity);
        Assert.Equal(Enumerable.Range(0, 9), Enum.GetValues<EveOrdinaryQualificationFailureKind>()
            .Take(9).Select(k => (int)k));
        var query = Query(plan); var s = query.BeginQualifiedEvaluation(); var e = query.BeginQualifiedExplanation();
        var first = EveOrdinaryQualification.Consume(plan, s);
        var second = EveOrdinaryQualification.Consume(plan, e);
        Assert.Equal(first.Reads, second.Reads);
        var row = Assert.Single(first.CompletedMissileFlights);
        var otherRow = Assert.Single(second.CompletedMissileFlights);
        Assert.NotSame(row, otherRow); Assert.Same(row.PairPlan, otherRow.PairPlan);
        Assert.NotSame(row.FinalWeapon, otherRow.FinalWeapon);
        var snapshot = first.Reads.ToArray(); var finalSnapshot = row.FinalWeapon.Reads.ToArray();
        var evaluation = s.CompleteUserEvaluation(first.PermitsUserReads);
        var explanation = e.CompleteUserExplanation(second.PermitsUserReads);
        Assert.Same(evaluation, s.CompleteUserEvaluation(first.PermitsUserReads));
        Assert.Same(explanation, e.CompleteUserExplanation(second.PermitsUserReads));
        Assert.Equal(snapshot, first.Reads); Assert.Equal(finalSnapshot, row.FinalWeapon.Reads);
        Assert.Equal(8, row.FinalWeapon.Reads.Count); Assert.Equal(4, row.Reads.Count);
        ExplanationAssertions.ReadOnly(plan.FlightPlan!.Pairs); ExplanationAssertions.ReadOnly(row.PairPlan.Roots);
        ExplanationAssertions.ReadOnly(first.CompletedMissileFlights); ExplanationAssertions.ReadOnly(row.Reads);
        var again = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionState, again.Failure!.Kind);
        Assert.Empty(again.CompletedMissileFlights);
        var otherRoots = EveNativeQualificationRootAdmission.Admit(f.Plan, plan.RootPlan.Roots).Plan!;
        var mismatch = Query(plan, roots: otherRoots).BeginQualifiedEvaluation();
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionBinding,
            EveOrdinaryQualification.Consume(plan, mismatch).Failure!.Kind);
        Assert.Empty(mismatch.Reads);
    }
}
