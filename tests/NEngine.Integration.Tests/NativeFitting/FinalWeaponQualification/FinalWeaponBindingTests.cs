using System.Reflection;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;

public sealed class FinalWeaponBindingTests
{
    [Fact]
    public void Planning_requires_original_completed_scope1_before_adding_any_weapon_roots()
    {
        using var f = new EffectFixture(FinalWeaponFixture.Files(), InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f); var app = plan.Application;
        var charge = plan.WeaponPlan!.ChargeValidation;
        var raw = EveOrdinaryChargeValidation.Validate(f.Plan);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeScope,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, raw).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeMissing,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, null!).Error!.Category);
        var other = EveFitInstanceAdmission.Compile(
            InstanceFixture.Bytes(InstanceFixture.BasicRequest()), f.Data).Plan!;
        Assert.Equal(other.InputSha256, f.Plan.InputSha256);
        var otherCharge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(other);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeBinding,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, otherCharge).Error!.Category);
        var badFiles = FinalWeaponFixture.Files(); WeaponSourceFixture.Value(badFiles, 20, 51, 0);
        using var rejected = new EffectFixture(badFiles, InstanceFixture.BasicRequest());
        var rejectedCharge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(rejected.Plan);
        Assert.Equal(EveOrdinaryChargeStatus.Rejected, rejectedCharge.Status);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ChargeRejected,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, rejectedCharge).Error!.Category);
        var noInstallation = EveOrdinaryEffectApplication.Compile(f.Plan, f.Data);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.InstallationMissing,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(noInstallation, charge).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ApplicationRejected,
            EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(null!, charge).Error!.Category);
        Assert.Empty(typeof(EveOrdinaryWeaponQualificationPlan).GetConstructors());
        Assert.Empty(typeof(EveOrdinaryWeaponPairPlan).GetConstructors());
        Assert.Empty(typeof(EveOrdinaryCompletedWeaponCheck).GetConstructors());
    }

    [Theory]
    [InlineData("mixed")] [InlineData("offline")] [InlineData("unloaded")]
    public void Nonsample_families_select_only_online_loaded_pairs_in_original_dotted_input_order(string mode)
    {
        foreach (var missile in new[] { false, true })
        {
            var request = InstanceFixture.BasicRequest();
            request["items"] = new JsonArray(new[] { "z.9", "a.1", "m.10" }.Select((id, index) =>
                (JsonNode?)new JsonObject { ["id"] = id, ["typeId"] = 20,
                    ["chargeTypeId"] = mode == "unloaded" || mode == "mixed" && index == 1 ? null : 30,
                    ["online"] = mode != "offline" && (mode != "mixed" || index != 0),
                    ["slotIndex"] = index }).ToArray());
            using var f = new EffectFixture(FinalWeaponFixture.Files(missile), request);
            var plan = FinalWeaponFixture.Plan(f);
            FinalWeaponAssertions.Plan(plan, plan.WeaponPlan!.ChargeValidation, request);
            var result = EveOrdinaryQualification.Consume(plan, Query(plan).BeginQualifiedEvaluation());
            Assert.True(result.IsComplete);
            Assert.Equal(mode == "mixed" ? new[] { "m.10" } : [],
                result.CompletedWeaponChecks.Select(w => w.Installation.InstanceId));
            if (mode == "mixed")
            {
                var row = Assert.Single(result.CompletedWeaponChecks);
                Assert.Equal(1, row.Pair.PairIndex); Assert.Equal(2, row.Pair.ModuleIndex);
                Assert.Equal("module.m.10", row.Pair.Module.Id); Assert.Equal("charge.m.10", row.Pair.Charge.Id);
                Assert.Equal(missile ? 8 : 13, row.Reads.Count);
            }
            else
            {
                Assert.NotNull(plan.WeaponPlan); Assert.Empty(plan.WeaponPlan.Pairs);
                Assert.Equal(FinalWeaponAssertions.Prefix(plan).Length, plan.RootPlan.Roots.Count);
            }
        }
    }

    [Fact]
    public void Old_constructor_signatures_deconstruction_scopes_and_closed_interleaved_results_remain_real()
    {
        using var f = new EffectFixture(FinalWeaponFixture.Files(), InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f); var query = Query(plan);
        var s = query.BeginQualifiedEvaluation(); var e = query.BeginQualifiedExplanation();
        var first = EveOrdinaryQualification.Consume(plan, s);
        var second = EveOrdinaryQualification.Consume(plan, e);
        Assert.Equal(first.Reads, second.Reads);
        Assert.NotSame(first.CompletedWeaponChecks[0], second.CompletedWeaponChecks[0]);
        var snapshot = first.Reads.ToArray();
        var evaluated = s.CompleteUserEvaluation(first.PermitsUserReads);
        var explained = e.CompleteUserExplanation(second.PermitsUserReads);
        Assert.Same(evaluated, s.CompleteUserEvaluation(first.PermitsUserReads));
        Assert.Same(explained, e.CompleteUserExplanation(second.PermitsUserReads));
        Assert.Throws<InvalidOperationException>(() => s.ReadNextQualificationRoot());
        Assert.Equal(snapshot, first.Reads); ExplanationAssertions.ReadOnly(first.Reads);
        ExplanationAssertions.ReadOnly(first.CompletedWeaponChecks);
        var again = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionState, again.Failure!.Kind);
        Assert.Equal(snapshot, again.Reads); Assert.Empty(again.CompletedWeaponChecks);
        var otherRoots = EveNativeQualificationRootAdmission.Admit(f.Plan, plan.RootPlan.Roots).Plan!;
        var mismatch = Query(plan, roots: otherRoots).BeginQualifiedEvaluation();
        var binding = EveOrdinaryQualification.Consume(plan, mismatch);
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionBinding, binding.Failure!.Kind);
        Assert.Empty(mismatch.Reads);
        foreach (var groups in new[] { false, true })
        {
            var old = (groups ? EveOrdinaryQualificationPlanning.CreateWithGroups(plan.Application)
                : EveOrdinaryQualificationPlanning.Create(plan.Application)).Plan!;
            Assert.Null(old.WeaponPlan);
            var result = EveOrdinaryQualification.Consume(old, Query(old).BeginQualifiedEvaluation());
            Assert.Equal(groups ? 1 : 0, (int)result.Scope); Assert.Empty(result.CompletedWeaponChecks);
            Assert.True(result.IsComplete);
            var copy = (EveOrdinaryQualificationPlan)Constructor(typeof(EveOrdinaryQualificationPlan), 5)
                .Invoke([old.Application, old.RootPlan, old.RigSize, 0, old.GroupPlan]);
            Assert.Same(old.Application, copy.Application); Assert.Same(old.RootPlan, copy.RootPlan);
            Assert.Null(copy.WeaponPlan); Assert.Same(old.GroupPlan, copy.GroupPlan);
            var copiedResult = (EveOrdinaryQualificationResult)Constructor(typeof(EveOrdinaryQualificationResult), 6)
                .Invoke([old, null, new List<EveOrdinaryQualificationDiagnostic>(),
                    new List<EveOrdinaryQualificationDiagnostic>(), new List<EveOrdinaryQualificationResource>(),
                    result.Reads]);
            Assert.Equal(result.Scope, copiedResult.Scope); Assert.Empty(copiedResult.CompletedWeaponChecks);
        }
        var failure = new EveOrdinaryQualificationFailure(EveOrdinaryQualificationFailureKind.Unit, "EVE_UNIT", "x",
            2, first.Reads[2], null);
        var (kind, code, message, index, attempt, capability) = failure;
        Assert.Equal(EveOrdinaryQualificationFailureKind.Unit, kind); Assert.Equal("EVE_UNIT", code);
        Assert.Equal("x", message); Assert.Equal(2, index); Assert.Same(first.Reads[2], attempt);
        Assert.Null(capability); Assert.Null(failure.WeaponContext); Assert.Null(failure.Details);
        Assert.Null(failure.Issues);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, Enum.GetValues<EveOrdinaryQualificationFailureKind>()
            .Take(6).Select(k => (int)k));
        foreach (var type in new[] { typeof(EveNativeStaticResult), typeof(EveNativeStaticExplanationResult) })
            foreach (var count in new[] { 3, 4, 6, 7 }) Assert.NotNull(Constructor(type, count));
    }

    private static ConstructorInfo Constructor(Type type, int count)
        => Assert.Single(type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic),
            c => c.GetParameters().Length == count);
}
