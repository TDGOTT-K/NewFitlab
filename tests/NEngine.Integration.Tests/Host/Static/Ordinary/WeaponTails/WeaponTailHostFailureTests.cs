using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;

public sealed class WeaponTailHostFailureTests
{
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Later_tail_failure_keeps_earlier_tail_current_final_flight_and_original_rule_results(
        bool missile, bool explain)
    {
        var files = WeaponTailFixture.Files(missile: missile);
        var request = WeaponTailFixture.Request(); WeaponTailFixture.SecondModule(files, request);
        Value(files, 21, 38, 0); Value(files, 10, 48, 0); Value(files, 10, 49, 2); Value(files, 10, 14, 1);
        using var fixture = new EffectFixture(files, request);
        var service = new EveNativeStaticService(fixture.Data);
        StaticAttributeQuery[] users = [new("bad", 49), new("ship", 49), new("ship", 48)];
        var input = InstanceFixture.Bytes(request);
        var replay = explain ? service.ExplainOrdinaryInitialEvaluation(input, users) : null;
        var value = explain ? null : service.EvaluateOrdinary(input, users);
        var result = replay?.Qualification ?? value!.Qualification!;
        var evaluation = replay?.Explanation?.Evaluation ?? value!.Evaluation!;
        var query = (replay?.GraphAdmission ?? value!.GraphAdmission)!.Query!;
        Assert.Equal(EveNativeStaticState.QualificationRejected, replay?.State ?? value!.State);
        WeaponTailHostLayout.Plan(result.Plan, replay?.ChargeValidation ?? value!.ChargeValidation!, request);
        WeaponTailHostOwnership.Check(replay?.Application ?? value!.Application!,
            replay?.QualificationPlanning ?? value!.QualificationPlanning!, result, query, evaluation);
        Assert.Equal("EVE_RELOAD_VOLUME", result.Failure!.Code);
        // Frozen EveReload.MagazineCharges rejects this explicit zero before projection.
        Assert.Equal("Explicit finite positive magazine and charge volumes required.", result.Failure.Message);
        Assert.Null(result.Failure.Details); Assert.Null(result.Failure.Issues);
        Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
        Assert.Equal(2, result.CompletedWeaponChecks.Count);
        Assert.Equal(missile ? 2 : 0, result.CompletedMissileFlights.Count);
        var first = Assert.Single(result.CompletedWeaponTails);
        Assert.Same(result.CompletedWeaponChecks[0], first.Final); Assert.True(first.Reload!.Succeeded);
        var context = Assert.IsType<EveOrdinaryWeaponReloadResult>(result.Failure.ReloadContext);
        Assert.Same(result.CompletedWeaponChecks[1], context.Final); Assert.False(context.Succeeded);
        Assert.Null(context.Projection); Assert.Null(result.Failure.Attempt); Assert.Null(result.Failure.ReadIndex);
        Assert.Null(result.Failure.WeaponContext);
        Assert.Equal(5, result.Resources.Count);
        Assert.Equal("RESOURCE_EXCEEDED", Assert.Single(result.Warnings).Code);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("SLOT_UNAVAILABLE", diagnostic.Code); Assert.Equal("a.gun.3", diagnostic.InstanceId);
        Assert.Same(result.Reads[1], Assert.Single(diagnostic.Sources));
        WeaponTailHostLayout.Actual(result, null);
        Assert.Equal(result.Plan.RootPlan.Roots.Count, result.Reads.Count + 6);
        Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 352 or 283 or 1271);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.All(evaluation.Results.Skip(1), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
        Assert.Empty(evaluation.CompletedRootIndices); Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (replay is not null)
        {
            Assert.Empty(replay.Explanation!.Reads);
            FinalWeaponAssertions.Sources(result, query, null, replay.Explanation);
            OrdinaryAssertions.Explanation(replay.Explanation);
        }
    }
}
