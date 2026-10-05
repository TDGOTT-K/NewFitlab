using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;

public sealed class FinalWeaponQualificationTests
{
    public static IEnumerable<object[]> Cases => FinalWeaponCases.All.SelectMany(c =>
        new[] { new object[] { c.Id, false }, new object[] { c.Id, true } });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Same_session_final_projection_matches_five_approved_complete_references(string id, bool explain)
    {
        var c = FinalWeaponCases.All.Single(c => c.Id == id);
        var changes = new JsonArray(); var input = WeaponCases.Input(c);
        using var f = new WeaponFixture(WeaponCases.Files(c, changes), input);
        var expected = FinalWeaponAssertions.Frozen(id);
        // Preserve and execute the complete original source inventory and both public entry points.
        HullJson.Equal(expected, FinalWeaponObservation.Read(f, c, changes), id);
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(f.Plan);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        Assert.True(app.Succeeded);
        var planning = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, charge);
        Assert.Null(planning.Error); var plan = planning.Plan!;
        FinalWeaponAssertions.Plan(plan, charge, JsonNode.Parse(input)!.AsObject());
        var query = Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        Assert.Empty(session.Reads);
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.False(session.IsCompleted); Assert.Same(app, result.Plan.Application);
        FinalWeaponAssertions.Outcome(expected, result);
        var replay = explain ? session.CompleteUserExplanation(result.PermitsUserReads) : null;
        var evaluation = replay?.Evaluation ?? session.CompleteUserEvaluation(result.PermitsUserReads);
        Assert.Same(plan.RootPlan, query.QualificationRootPlan);
        Assert.Same(f.Plan, query.InstancePlan);
        for (var i = 0; i < result.Reads.Count; i++) Assert.Same(session.Reads[i], result.Reads[i]);
        Assert.Equal(result.Reads, evaluation.Qualification!.Reads);
        FinalWeaponAssertions.Sources(result, query, expected["Analysis"], replay);
        Assert.Equal(result.PermitsUserReads ? 2 : 0, evaluation.CompletedRootIndices.Count);
        if (!result.PermitsUserReads && replay is not null) Assert.Empty(replay.Reads);
        ChargeAssertions.Pending(f.Plan);
        if (c.Attribute == 0 && !c.Caracal)
            foreach (var p in plan.WeaponPlan!.Pairs)
            {
                var reads = result.Reads.Skip(p.RootOffset).Take(13).Where(r => r.Key.Attribute == 64).ToArray();
                Assert.Equal(4, reads.Length); Assert.Single(reads.Select(r => r.Slot).Distinct());
                Assert.Equal(new[] { 1, 3, 5, 7 }, reads.Select(r => r.ReadIndex - p.RootOffset));
                Assert.Equal(4, reads.Distinct(ReferenceEqualityComparer.Instance).Count());
            }
        if (c.Caracal) Assert.DoesNotContain(result.Reads, r => r.Key.Attribute == 64);
    }
}
