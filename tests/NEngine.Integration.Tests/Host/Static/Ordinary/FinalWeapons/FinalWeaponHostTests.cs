using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.FinalWeapons;

public sealed class FinalWeaponHostTests
{
    public static IEnumerable<object[]> Cases => FinalWeaponQualificationTests.Cases;

    [Theory]
    [MemberData(nameof(Cases))]
    public void Host_consumes_original_charge_and_preserves_reference_projection_and_publication(
        string id, bool explain)
    {
        var c = FinalWeaponCases.All.Single(c => c.Id == id);
        var input = WeaponCases.Input(c);
        using var f = new WeaponFixture(WeaponCases.Files(c, []), input);
        var service = new EveNativeStaticService(f.Data);
        StaticAttributeQuery[] users = [new("bad", 49), new("ship", 49), new("ship", 48)];
        var replay = explain ? service.ExplainOrdinaryInitialEvaluation(input, users) : null;
        var value = explain ? null : service.EvaluateOrdinary(input, users);
        var result = replay?.Qualification ?? value!.Qualification!;
        var charge = replay?.ChargeValidation ?? value!.ChargeValidation!;
        var planning = replay?.QualificationPlanning ?? value!.QualificationPlanning!;
        var app = replay?.Application ?? value!.Application!;
        var graph = replay?.GraphAdmission ?? value!.GraphAdmission!;
        var evaluation = replay?.Explanation?.Evaluation ?? value!.Evaluation!;
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        WeaponTailHostLayout.Plan(result.Plan, charge, JsonNode.Parse(input)!.AsObject());
        WeaponTailHostOutcome.FinalReference(FinalWeaponAssertions.Frozen(id), result);
        WeaponTailHostOwnership.Check(app, planning, result, graph.Query!, evaluation);
        FinalWeaponAssertions.Sources(result, graph.Query!, FinalWeaponAssertions.Frozen(id)["Analysis"],
            replay?.Explanation);
        Assert.Equal(result.PermitsUserReads ? EveNativeStaticState.Evaluated
            : EveNativeStaticState.QualificationRejected, replay?.State ?? value!.State);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.Equal(result.PermitsUserReads ? new[] { 1, 2 } : [], evaluation.CompletedRootIndices);
        Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (result.PermitsUserReads) Assert.All(evaluation.Results.Skip(1),
            r => Assert.Equal(StaticQueryStatus.Success, r.Status));
        else
        {
            Assert.All(evaluation.Results.Skip(1), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
            if (replay is not null) Assert.Empty(replay.Explanation!.Reads);
        }
        if (replay is not null) OrdinaryAssertions.Explanation(replay.Explanation!);
    }
}
