using System.Reflection;
using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;

public sealed class WeaponTailBindingTests
{
    [Fact]
    public void Tail_planning_requires_original_application_and_completed_charge_scope()
    {
        using var fixture = new EffectFixture(WeaponTailFixture.Files(), WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); var app = plan.Application;
        var charge = plan.WeaponPlan!.ChargeValidation;
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeMissing,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(app, null!).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeScope,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(app,
                EveOrdinaryChargeValidation.Validate(fixture.Plan)).Error!.Category);
        var other = EveFitInstanceAdmission.Compile(
            InstanceFixture.Bytes(WeaponTailFixture.Request()), fixture.Data).Plan!;
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeBinding,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(app,
                EveOrdinaryChargeValidation.ValidateWithWeaponSources(other)).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ApplicationRejected,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(null!, charge).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.InstallationMissing,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(
                EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data), charge).Error!.Category);
        var session = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        var again = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionState, again.Failure!.Kind);
        Assert.Empty(again.CompletedWeaponTails); Assert.Equal(result.Reads, again.Reads);
        var roots = EveNativeQualificationRootAdmission.AdmitWithReloadSpans(fixture.Plan,
            plan.RootPlan.Roots, plan.RootPlan.ReloadSpans).Plan!;
        Assert.Equal(roots.RootPlanSha256, plan.RootPlan.RootPlanSha256);
        var mismatch = Query(plan, roots: roots).BeginQualifiedEvaluation();
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionBinding,
            EveOrdinaryQualification.Consume(plan, mismatch).Failure!.Kind);
        Assert.Empty(mismatch.Reads);
        foreach (var type in new[] { typeof(EveOrdinaryWeaponTailPairPlan),
            typeof(EveOrdinaryWeaponTailQualificationPlan), typeof(EveOrdinaryCompletedWeaponTail) })
            Assert.Empty(type.GetConstructors());
    }

    [Theory]
    [InlineData("empty")] [InlineData("offline")] [InlineData("unloaded")]
    public void No_selected_pair_keeps_nonnull_scope4_and_original_eager_root_identity(string mode)
    {
        var request = WeaponTailFixture.Request(mode == "empty" ? 0 : 2);
        foreach (var item in request["items"]!.AsArray())
            if (mode == "offline") item!["online"] = false;
            else item!["chargeTypeId"] = null;
        using var fixture = new EffectFixture(WeaponTailFixture.Files(), request);
        var plan = WeaponTailFixture.Plan(fixture);
        Assert.NotNull(plan.TailPlan); Assert.Empty(plan.TailPlan.Pairs); Assert.Empty(plan.RootPlan.ReloadSpans);
        var old = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(
            plan.Application, plan.WeaponPlan!.ChargeValidation).Plan!;
        Assert.Equal(old.RootPlan.RootPlanSha256, plan.RootPlan.RootPlanSha256);
        var session = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal(4, (int)result.Scope); Assert.True(result.IsComplete);
        Assert.Empty(result.CompletedWeaponChecks); Assert.Empty(result.CompletedMissileFlights);
        Assert.Empty(result.CompletedWeaponTails); Assert.Equal(2, session.CompleteUserEvaluation(true).Results.Count);
    }

    [Fact]
    public void Old_plan_result_constructors_scopes_enum_values_and_failure_deconstruct_remain_real()
    {
        using var fixture = new EffectFixture(WeaponTailFixture.Files(), WeaponTailFixture.Request());
        var tailPlan = WeaponTailFixture.Plan(fixture); var app = tailPlan.Application;
        var charge = tailPlan.WeaponPlan!.ChargeValidation;
        var plans = new[] { EveOrdinaryQualificationPlanning.Create(app).Plan!,
            EveOrdinaryQualificationPlanning.CreateWithGroups(app).Plan!,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, charge).Plan!,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(app, charge).Plan! };
        for (var i = 0; i < plans.Length; i++)
        {
            var old = plans[i]; Assert.Null(old.TailPlan);
            var result = EveOrdinaryQualification.Consume(old, Query(old).BeginQualifiedEvaluation());
            Assert.Equal(i, (int)result.Scope); Assert.True(result.IsComplete);
            Assert.Empty(result.CompletedWeaponTails);
            foreach (var arity in new[] { 5, 6, 7 })
            {
                object?[] args = [old.Application, old.RootPlan, old.RigSize, 0, old.GroupPlan,
                    old.WeaponPlan, old.FlightPlan];
                var copy = (EveOrdinaryQualificationPlan)Constructor(typeof(EveOrdinaryQualificationPlan), arity)
                    .Invoke(args[..arity]);
                Assert.Null(copy.TailPlan); Assert.Same(old.Application, copy.Application);
                Assert.Same(old.RootPlan, copy.RootPlan);
            }
            foreach (var arity in new[] { 6, 7, 8 })
            {
                object?[] args = [old, null, new List<EveOrdinaryQualificationDiagnostic>(),
                    new List<EveOrdinaryQualificationDiagnostic>(), new List<EveOrdinaryQualificationResource>(),
                    result.Reads, result.CompletedWeaponChecks.ToList(), result.CompletedMissileFlights.ToList()];
                var copy = (EveOrdinaryQualificationResult)Constructor(typeof(EveOrdinaryQualificationResult), arity)
                    .Invoke(args[..arity]);
                Assert.Equal(i, (int)copy.Scope); Assert.Empty(copy.CompletedWeaponTails);
            }
        }
        var failure = new EveOrdinaryQualificationFailure(EveOrdinaryQualificationFailureKind.Unit, "EVE_UNIT", "key");
        var (kind, code, message, index, attempt, capability) = failure;
        Assert.Equal(EveOrdinaryQualificationFailureKind.Unit, kind); Assert.Equal("EVE_UNIT", code);
        Assert.Equal("key", message); Assert.Null(index); Assert.Null(attempt); Assert.Null(capability);
        Assert.Null(failure.ReloadContext); Assert.DoesNotContain("ReloadContext", JsonSerializer.Serialize(failure));
        Assert.Equal(Enumerable.Range(0, 10), Enum.GetValues<EveOrdinaryQualificationFailureKind>()
            .Take(10).Select(k => (int)k));
        Assert.Equal(10, (int)EveOrdinaryQualificationFailureKind.WeaponReload);
        Assert.Equal(new[] { 0, 1, 2, 3 }, Enum.GetValues<EveOrdinaryWeaponOperation>().Select(k => (int)k));
    }

    [Theory]
    [InlineData(1)] [InlineData(256)] [InlineData(257)]
    public void Weapon_tail_roots_do_not_change_original_user_query_budget(int count)
    {
        var files = WeaponTailFixture.Files();
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        for (var i = 0; i < count; i++)
        {
            var row = InstanceFixture.Attribute(990100 + i); row["defaultValue"] = 1; definitions.Add(row);
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture);
        var users = Enumerable.Range(990100, count).Select(i => new StaticAttributeQuery("ship", i, true)).ToArray();
        var admission = EveNativeGraphAdmission.CompileExpandedQualified(fixture.Plan, fixture.Data,
            plan.Application.Plan!.Expansions, users, plan.RootPlan);
        if (count == 257) Assert.Equal(EveNativeGraphFailure.Budget, admission.Error!.Category);
        else
        {
            Assert.Null(admission.Error); var session = admission.Query!.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, session); Assert.True(result.IsComplete);
            var published = session.CompleteUserEvaluation(true);
            Assert.Equal(count, published.CompletedRootIndices.Count);
            Assert.Equal(count - 1, published.Results[^1].RequestIndex);
        }
    }

    private static ConstructorInfo Constructor(Type type, int count)
        => Assert.Single(type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic),
            c => c.GetParameters().Length == count);
}
