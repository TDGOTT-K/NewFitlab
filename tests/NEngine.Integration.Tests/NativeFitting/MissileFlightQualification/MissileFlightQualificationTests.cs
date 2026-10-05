using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.MissileFlightReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightQualification;

public sealed class MissileFlightQualificationTests
{
    public static IEnumerable<object[]> Cases => MissileFlightCases.All.SelectMany(c =>
        new[] { new object[] { c.Id, false }, new object[] { c.Id, true } });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Both_sessions_match_five_complete_approved_public_observations(string id, bool explain)
    {
        var c = MissileFlightCases.All.Single(c => c.Id == id);
        var changes = new JsonArray();
        using var f = new WeaponFixture(MissileFlightCases.Files(c, changes), MissileFlightCases.Input());
        var expected = MissileFlightReferenceTests.Expected(id);
        HullJson.Equal(expected, MissileFlightCapture.Observe(f, changes), id);
        var plan = MissileFlightFixture.Plan(f.Plan, f.Data);
        MissileFlightFixture.AssertPlan(plan);
        var query = Query(plan);
        var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        Assert.Empty(s.Reads);
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(3, (int)result.Scope); Assert.False(s.IsCompleted);
        Assert.Same(plan.Application, result.Plan.Application);
        if (c.Attribute != 0)
        {
            Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
            Assert.Empty(result.CompletedMissileFlights); Assert.Single(result.CompletedWeaponChecks);
            var failure = result.Failure!;
            var projection = Serialize(new { failure.Code, failure.Message, failure.Details, failure.Issues });
            HullJson.Equal(expected["AnalyzeFailure"], projection, "AnalyzeFailure");
            HullJson.Equal(expected["CompileFailure"], projection, "CompileFailure");
            Assert.Equal(c.SignatureUnit ? EveOrdinaryQualificationFailureKind.Unit
                : EveOrdinaryQualificationFailureKind.MissileFlight, failure.Kind);
            Assert.Equal(plan.FlightPlan!.Pairs[0].RootOffset + 4, result.Reads.Count);
            Assert.Same(plan.WeaponPlan!.Pairs[0], failure.WeaponContext!.PairPlan);
            if (c.SignatureUnit) Assert.Same(result.Reads[^1], failure.Attempt);
            else { Assert.Null(failure.Attempt); Assert.Null(failure.ReadIndex); }
        }
        else
        {
            Assert.True(result.IsComplete); Assert.True(result.PermitsUserReads); Assert.Null(result.Failure);
            Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
            Assert.Equal(expected["Analysis"]!["Weapons"]!.AsObject().Count, result.CompletedWeaponChecks.Count);
            Assert.Equal(result.CompletedWeaponChecks.Count, result.CompletedMissileFlights.Count);
            foreach (var row in result.CompletedMissileFlights)
            {
                var weapon = expected["Analysis"]!["Weapons"]![row.Installation.InstanceId]!;
                var flight = weapon["MissileFlight"]!;
                Bits(flight["SpeedMetersPerSecond"], row.SpeedMetersPerSecond);
                Bits(flight["LifetimeSeconds"], row.LifetimeSeconds);
                Bits(flight["Hitpoints"], row.HitPoints);
                Bits(flight["SignatureRadiusMeters"], row.SignatureRadiusMeters);
                Bits(flight["NominalPathMeters"], row.NominalPath.Value); Assert.True(row.NominalPath.Succeeded);
                Bits(weapon["CycleSeconds"], row.FinalWeapon.CycleSeconds);
                Bits(weapon["VolleyDamage"], row.FinalWeapon.VolleyDamage);
                foreach (var (name, index) in new[] { ("em", 0), ("explosive", 1), ("kinetic", 2), ("thermal", 3) })
                    Bits(weapon["Components"]![name], row.FinalWeapon.Components[index]);
                var application = weapon["MissileApplication"]!;
                Bits(application["ExplosionRadiusMeters"], row.FinalWeapon.Missile!.ExplosionRadius);
                Bits(application["ExplosionVelocityMetersPerSecond"], row.FinalWeapon.Missile.ExplosionVelocity);
                Bits(application["ReductionExponent"], row.FinalWeapon.Missile.DamageReductionFactor);
                Assert.Same(result.CompletedWeaponChecks.Single(w => w.Pair == row.Pair), row.FinalWeapon);
                Assert.Equal(8, row.FinalWeapon.Reads.Count); Assert.Equal(4, row.Reads.Count);
                Assert.Same(row.FinalWeapon.PairPlan, row.PairPlan.FinalPairPlan);
                Assert.Same(row.FinalWeapon.CompletedPair, row.CompletedPair);
                Assert.Same(row.FinalWeapon.Installation, row.Installation);
                Assert.Equal(6450, row.SpeedMetersPerSecond);
                var signature = row.Reads[3].Source;
                Assert.Null(signature.ExplicitValue); Assert.Equal("declared_dogma_default", signature.Origin);
                Assert.Same(signature.Definition.Record, signature.BaseSource);
                var inventory = expected["Sources"]!["FlightInventory"]!.AsArray()
                    .Single(v => v!["Id"]!.GetValue<string>() == row.Installation.InstanceId)!["Values"]!.AsArray();
                for (var i = 0; i < row.Reads.Count; i++)
                {
                    var read = row.Reads[i]; var source = read.Source;
                    Assert.Same(result.Reads[row.PairPlan.RootOffset + i], read);
                    HullJson.Equal(inventory[i]!["Definition"], Serialize(source.Definition), "definition");
                    HullJson.Equal(inventory[i]!["ExplicitInstance"], Serialize(source.ExplicitValue), "explicit");
                    Assert.Equal(query.Expansions.SelectMany(e => e.Edges)
                        .Where(e => e.TargetId == read.Key.Item && e.TargetAttribute == read.Key.Attribute)
                        .Select(e => e.Id), source.Modifiers.Select(m => m.Edge.Id));
                    var bindings = inventory[i]!["Bindings"]!.AsArray();
                    Assert.Equal(bindings.Count, source.Modifiers.Count);
                    foreach (var modifier in source.Modifiers)
                    {
                        var binding = bindings.Single(b => b!["Modifier"]!["Id"]!.GetValue<string>()
                            == modifier.Edge.Id)!;
                        HullJson.Equal(binding["SourceInstance"], Serialize(f.Plan.Instances
                            .Single(item => item.Id == modifier.Edge.SourceId)), "bound-source");
                        HullJson.Equal(binding["Effect"], Serialize(f.Data.Effects
                            .Single(effect => effect.Record.Id == modifier.Edge.EffectId)), "bound-effect");
                    }
                }
                ExplanationAssertions.ReadOnly(row.Reads);
            }
        }
        var replay = explain ? s.CompleteUserExplanation(result.PermitsUserReads) : null;
        var evaluation = replay?.Evaluation ?? s.CompleteUserEvaluation(result.PermitsUserReads);
        FinalWeaponAssertions.Sources(result, query, expected["Analysis"], replay);
        Assert.Equal(result.PermitsUserReads ? 2 : 0, evaluation.CompletedRootIndices.Count);
        Assert.Equal(result.Reads, evaluation.Qualification!.Reads);
        for (var i = 0; i < result.Reads.Count; i++) Assert.Same(s.Reads[i], result.Reads[i]);
        foreach (var final in result.CompletedWeaponChecks)
            for (var i = 0; i < final.Reads.Count; i++)
                Assert.Same(result.Reads[final.PairPlan.RootOffset + i], final.Reads[i]);
        if (!result.PermitsUserReads && replay is not null) Assert.Empty(replay.Reads);
        ExplanationAssertions.ReadOnly(result.CompletedMissileFlights);
        ExplanationAssertions.ReadOnly(result.CompletedWeaponChecks); ExplanationAssertions.ReadOnly(result.Reads);
        ChargeAssertions.Pending(f.Plan);
    }

    private static void Bits(JsonNode? expected, double actual)
        => Assert.Equal(expected!.GetValue<string>(), BitConverter.DoubleToInt64Bits(actual).ToString("x16"));
}
