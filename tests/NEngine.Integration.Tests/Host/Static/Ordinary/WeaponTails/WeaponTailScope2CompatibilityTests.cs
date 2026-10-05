using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.Host.Static.Ordinary.FinalWeapons;
using NEngine.Integration.Tests.Host.Static.Ordinary.Groups;
using NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.GroupReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.GroupQualification.GroupQualificationFixture;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;

public sealed class WeaponTailScope2CompatibilityTests
{
    public static IEnumerable<object[]> Cases => GroupCases.All.Where(c => !c.InvalidActive).SelectMany(c =>
        new[] { new object[] { c.Id, false }, new object[] { c.Id, true } });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Original_scope2_group_contract_executes_original_helpers_on_real_session(string id, bool explain)
    {
        var c = GroupCases.All.Single(c => c.Id == id); var request = GroupCases.Request(c);
        using var fixture = new EffectFixture(GroupCases.Files(c, []), request);
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(fixture.Plan);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(fixture.Plan, fixture.Data);
        Assert.True(app.Succeeded);
        var planning = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, charge);
        Assert.True(planning.Succeeded); var plan = planning.Plan!;
        var expected = Frozen("expected", id);
        GroupHostAssertions.Plan(plan, expected["Sources"]!,
            FinalWeaponAssertions.Tail(request, fixture.Data).Select(t => t.Key).ToArray());
        var query = Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        Assert.Empty(session.Reads);
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.False(session.IsCompleted); Assert.Null(plan.TailPlan); Assert.Null(plan.FlightPlan);
        FinalWeaponGroupAssertions.Compare(expected, result);
        var replay = explain ? session.CompleteUserExplanation(result.PermitsUserReads) : null;
        var evaluation = replay?.Evaluation ?? session.CompleteUserEvaluation(result.PermitsUserReads);
        NumericHostAssertions.Ownership(app, planning, result, query, evaluation);
        Assert.Equal(2, (int)result.Scope);
        Assert.Empty(result.CompletedWeaponTails); Assert.Empty(result.CompletedMissileFlights);
        if (replay is not null) OrdinaryAssertions.Explanation(replay);
    }
}
