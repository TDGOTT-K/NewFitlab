using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightQualification;

public sealed class MissileFlightPrefixTests
{
    [Theory]
    [InlineData("first", false)] [InlineData("first", true)]
    [InlineData("later-rule", false)] [InlineData("later-rule", true)]
    [InlineData("later-fault", false)] [InlineData("later-fault", true)]
    [InlineData("later-unsupported", false)] [InlineData("later-unsupported", true)]
    [InlineData("later-final", false)] [InlineData("later-final", true)]
    public void Local_pair_failure_preserves_completed_prefix_and_does_not_read_the_next_pair(
        string kind, bool explain)
    {
        var files = MissileFlightFixture.Files();
        var charge = ApplicationFixture.Rows(files, "typeDogma").Single(r => r["_key"]!.GetValue<int>() == 30);
        WeaponSourceFixture.Edit(files, "typeDogma", 31, r =>
        {
            r["dogmaAttributes"] = charge["dogmaAttributes"]!.DeepClone();
            r["dogmaEffects"] = new JsonArray();
        });
        if (kind == "first")
        {
            WeaponSourceFixture.Value(files, 30, 37, 0);
            WeaponSourceFixture.Value(files, 31, 654, 0); // Later final would reject, but must never be read.
        }
        else if (kind == "later-rule") WeaponSourceFixture.Value(files, 31, 9, 0);
        else if (kind == "later-fault") WeaponSourceFixture.DropValue(files, 31, 37);
        else if (kind == "later-final") WeaponSourceFixture.Value(files, 31, 654, 0);
        else
        {
            ApplicationFixture.AddEffect(files, 990002, 0,
                EffectFixture.Modifier("itemID", "ItemModifier", operation: 2, from: 37, target: 37));
            WeaponSourceFixture.Edit(files, "typeDogma", 31, r => r["dogmaEffects"]!.AsArray().Add(
                new JsonObject { ["effectID"] = 990002, ["isDefault"] = false }));
        }
        Value(files, 20, 50, 10); Value(files, 10, 48, 1); Value(files, 10, 14, 0);
        var request = MissileFlightFixture.Request(); request["items"]![1]!["chargeTypeId"] = 31;
        using var f = new EffectFixture(files, request);
        var plan = MissileFlightFixture.Plan(f); MissileFlightFixture.AssertPlan(plan);
        var old = EveOrdinaryQualificationPlanning.CreateWithGroups(plan.Application).Plan!;
        var before = EveOrdinaryQualification.Consume(old, Query(old).BeginQualifiedEvaluation());
        Assert.Single(before.Warnings); Assert.NotEmpty(before.Diagnostics);
        var query = Query(plan); var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads); Assert.False(s.IsCompleted);
        Equal(Serialize(before.Resources.Select(r => new { r.Id, r.Unit, r.Used, r.Capacity })),
            Serialize(result.Resources.Select(r => new { r.Id, r.Unit, r.Used, r.Capacity })));
        Equal(Serialize(before.Warnings.Select(w => new { w.Code, w.Message, w.InstanceId, w.Details })),
            Serialize(result.Warnings.Select(w => new { w.Code, w.Message, w.InstanceId, w.Details })));
        Equal(Serialize(before.Diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details, d.Origin })),
            Serialize(result.Diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details, d.Origin })));
        for (var i = 0; i < before.Diagnostics.Count; i++)
        {
            var expectedSources = before.Diagnostics[i].Sources; var actualSources = result.Diagnostics[i].Sources;
            Assert.Equal(expectedSources.Count, actualSources.Count);
            for (var j = 0; j < expectedSources.Count; j++)
            {
                var original = expectedSources[j]; var actual = actualSources[j];
                Assert.Equal(original.ReadIndex, actual.ReadIndex); Assert.Equal(original.Key, actual.Key);
                Assert.Equal(original.Status, actual.Status); Assert.Equal(original.Fault, actual.Fault);
                Assert.Equal(original.Location, actual.Location); Assert.Equal(original.ValueBits, actual.ValueBits);
                Equal(Serialize(original.Source), Serialize(actual.Source));
                Assert.Same(original.Source.Item, actual.Source.Item);
                Assert.Same(original.Source.Definition, actual.Source.Definition);
            }
        }
        var first = kind == "first"; var finalFailure = kind == "later-final";
        Assert.Equal(first || finalFailure ? 1 : 2, result.CompletedWeaponChecks.Count);
        Assert.Equal(first ? 0 : 1, result.CompletedMissileFlights.Count);
        var failing = plan.WeaponPlan!.Pairs[first ? 0 : 1];
        Assert.Same(failing, result.Failure!.WeaponContext!.PairPlan);
        Assert.Equal(first || kind == "later-rule" ? "EVE_MISSILE_FLIGHT"
            : finalFailure ? "MISSILE_APPLICATION_PARAMETERS"
            : kind == "later-fault" ? "QUALIFICATION_READ_FAULT" : "QUALIFICATION_UNSUPPORTED", result.Failure.Code);
        var flight = plan.FlightPlan!.Pairs[first ? 0 : 1];
        Assert.Equal(finalFailure ? failing.RootOffset + 8 : flight.RootOffset +
            (first || kind == "later-rule" ? 4 : kind == "later-fault" ? 1 : 0), result.Reads.Count);
        Assert.DoesNotContain(result.Reads.Skip(plan.WeaponPlan.Pairs[0].RootOffset),
            r => r.Key.Item is "module.m.10" or "charge.m.10");
        if (first) Assert.DoesNotContain(result.Reads.Skip(failing.RootOffset),
            r => r.Key.Item is "module.a.1" or "charge.a.1");
        foreach (var final in result.CompletedWeaponChecks)
        {
            Assert.Equal(8, final.Reads.Count); ExplanationAssertions.ReadOnly(final.Reads);
            for (var i = 0; i < final.Reads.Count; i++)
                Assert.Same(result.Reads[final.PairPlan.RootOffset + i], final.Reads[i]);
        }
        foreach (var row in result.CompletedMissileFlights)
        {
            Assert.Same(result.CompletedWeaponChecks[0], row.FinalWeapon);
            for (var i = 0; i < row.Reads.Count; i++)
                Assert.Same(result.Reads[row.PairPlan.RootOffset + i], row.Reads[i]);
        }
        foreach (var resource in result.Resources)
            foreach (var read in resource.Sources) Assert.Same(result.Reads[read.ReadIndex], read);
        foreach (var diagnostic in result.Diagnostics.Concat(result.Warnings))
            foreach (var read in diagnostic.Sources) Assert.Same(result.Reads[read.ReadIndex], read);
        var replay = explain ? s.CompleteUserExplanation(false) : null;
        var evaluation = replay?.Evaluation ?? s.CompleteUserEvaluation(false);
        Assert.Empty(evaluation.CompletedRootIndices); if (replay is not null) Assert.Empty(replay.Reads);
        // Slots belong to each independently compiled query; verify against its own topology, not the old plan.
        FinalWeaponAssertions.Sources(result, query, null, replay);
    }
}
