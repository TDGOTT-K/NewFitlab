using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.MissileFlightReference;
using NEngine.Integration.Tests.NativeFitting.ReloadReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;

public sealed class WeaponTailQualificationTests
{
    public static IEnumerable<object[]> Cases => new[]
        { "forward", "reverse", "flight-first", "reload-first", "skip", "select" }
        .SelectMany(c => new[] { new object[] { c, false }, new object[] { c, true } });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Mixed_pair_public_results_match_direct_frozen_core(string name, bool explain)
    {
        var changes = new JsonArray();
        var files = WeaponTailPublicCases.Files(name, changes);
        var input = WeaponTailPublicCases.Input(name);
        using var fixture = new WeaponFixture(files, input);
        // Independent raw Core executes both public entrances before the new qualification.
        var expected = ReloadObservation.Observe(fixture, input);
        Assert.True(expected["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(expected["PublicCompileExecuted"]!.GetValue<bool>());
        Assert.Equal(name is "flight-first" or "reload-first", expected["AnalyzeFailure"] is not null);
        var plan = WeaponTailFixture.Plan(fixture.Plan, fixture.Data);
        WeaponTailAssertions.Layout(plan);
        var query = Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        Assert.Empty(session.Reads);
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.False(session.IsCompleted);
        WeaponTailAssertions.Outcome(expected, result); WeaponTailAssertions.Actual(result);
        if (name == "skip")
        {
            var gun = result.CompletedWeaponTails[0];
            Assert.Equal(1, gun.Pair.Module.Attributes[56].Value); Assert.Equal(0.9, Assert.Single(gun.Reads).Value);
            Assert.Equal("ONE_CHARGE_PER_ACTIVATION_REQUIRED", gun.Reason);
            Assert.Equal(2, result.CompletedWeaponTails.Count);
            Assert.Equal(plan.RootPlan.Roots.Count - 3, result.Reads.Count);
            Assert.DoesNotContain(result.Reads, r => r.Key.Item == gun.Pair.Module.Id
                && r.Key.Attribute is 38 or 1795);
        }
        if (name == "select")
        {
            var gun = result.CompletedWeaponTails[0];
            Assert.Equal(2, gun.Pair.Module.Attributes[56].Value); Assert.Equal(1, gun.Reads[0].Value);
            Assert.Equal(200, gun.Reload!.Projection!.MagazineCharges);
        }
        var replay = explain ? session.CompleteUserExplanation(result.PermitsUserReads) : null;
        var evaluation = replay?.Evaluation ?? session.CompleteUserEvaluation(result.PermitsUserReads);
        FinalWeaponAssertions.Sources(result, query, expected["Analysis"], replay);
        Assert.Equal(result.PermitsUserReads ? 2 : 0, evaluation.CompletedRootIndices.Count);
        Assert.Equal(result.Reads, evaluation.Qualification!.Reads);
        Assert.Equal(5, result.Resources.Count);
        if (name is "flight-first" or "reload-first")
        {
            Assert.Equal(name == "flight-first" ? "EVE_MISSILE_FLIGHT" : "EVE_RELOAD_VOLUME", result.Failure!.Code);
            Assert.Equal(name == "flight-first" ? 0 : 1, result.CompletedMissileFlights.Count);
            Assert.Null(result.Failure.Attempt); Assert.Null(result.Failure.ReadIndex);
            Assert.Equal(name == "reload-first", result.Failure.ReloadContext is not null);
            if (replay is not null) Assert.Empty(replay.Reads);
        }
    }

    [Fact]
    public void Complete_approved_reference_identities_and_original_bytes_are_retained()
    {
        ReloadBundle.Verify();
        var identity = JsonNode.Parse(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
            "tests/NEngine.Integration.Tests/NativeFitting/MissileFlightReference/identity.json")))!;
        MissileFlightHistoricalIdentity.Check(identity);
        Assert.Equal("6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f",
            WeaponCapture.Hash(typeof(NEngine.Core.Dogma.EveFitting).Assembly.Location));
    }
}
