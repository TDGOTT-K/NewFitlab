using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;

internal static class WeaponTailAssertions
{
    internal static void Outcome(JsonNode expected, EveOrdinaryQualificationResult result)
        => Outcome(expected, result, 4);

    internal static void Outcome(JsonNode expected, EveOrdinaryQualificationResult result, int scope)
    {
        Assert.Contains(scope, new[] { 4, 5, 6 });
        Assert.Equal(scope, (int)result.Scope);
        if (expected["AnalyzeFailure"] is { } error)
        {
            Assert.Null(expected["Analysis"]); Assert.Null(expected["Compile"]);
            Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
            var failure = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
            var actual = Serialize(new { failure.Code, failure.Message, failure.Details, failure.Issues });
            HullJson.Equal(error, actual, "AnalyzeFailure");
            HullJson.Equal(expected["CompileFailure"], actual, "CompileFailure");
            Assert.Empty(result.CompletedWeaponTails); Assert.Single(result.CompletedWeaponChecks);
            Assert.DoesNotContain(result.Reads, r => r.Key.Item is "module.z.gun.20" or "charge.z.gun.20"
                && r.Key.Attribute is 114 or 116 or 117 or 118 or 51);
            return;
        }
        Assert.Null(result.Failure); Assert.True(result.IsComplete); Assert.True(result.PermitsUserReads);
        var weapons = expected["Analysis"]!["Weapons"]!.AsObject();
        Assert.Equal(weapons.Select(p => p.Key), result.CompletedWeaponTails.Select(t => t.Installation.InstanceId));
        Assert.Equal(weapons.Count, result.CompletedWeaponChecks.Count);
        foreach (var tail in result.CompletedWeaponTails)
        {
            var row = weapons[tail.Installation.InstanceId]!;
            var final = tail.Final;
            Bits(row["CycleSeconds"], final.CycleSeconds); Bits(row["VolleyDamage"], final.VolleyDamage);
            Bits(row["NominalDps"], tail.NominalDps);
            var names = new[] { "em", "explosive", "kinetic", "thermal" };
            for (var i = 0; i < names.Length; i++) Bits(row["Components"]![names[i]], final.Components[i]);
            if (final.Turret is { } turret)
            {
                Assert.Null(final.Missile); Assert.Null(tail.Flight);
                Bits(row["Turret"]!["OptimalMeters"], turret.OptimalRange);
                var settings = row["Turret"]!["Settings"]!;
                Bits(settings["Tracking"], turret.Tracking);
                Bits(settings["SignatureResolutionMeters"], turret.SignatureResolution);
                Bits(settings["FalloffMeters"], turret.Falloff);
            }
            else
            {
                var missile = Assert.IsType<EveOrdinaryMissileParameters>(final.Missile);
                var settings = row["MissileApplication"]!;
                Bits(settings["ExplosionRadiusMeters"], missile.ExplosionRadius);
                Bits(settings["ExplosionVelocityMetersPerSecond"], missile.ExplosionVelocity);
                Bits(settings["ReductionExponent"], missile.DamageReductionFactor);
                var flight = Assert.IsType<EveOrdinaryCompletedMissileFlight>(tail.Flight);
                var expectedFlight = row["MissileFlight"]!;
                Bits(expectedFlight["SpeedMetersPerSecond"], flight.SpeedMetersPerSecond);
                Bits(expectedFlight["LifetimeSeconds"], flight.LifetimeSeconds);
                Bits(expectedFlight["Hitpoints"], flight.HitPoints);
                Bits(expectedFlight["SignatureRadiusMeters"], flight.SignatureRadiusMeters);
                Bits(expectedFlight["NominalPathMeters"], flight.NominalPath.Value);
                Assert.Same(final, flight.FinalWeapon);
            }
            Assert.Equal(row["ReloadUnsupportedReason"]?.GetValue<string>(), tail.Reason);
            if (row["Reload"] is { } reload)
            {
                Assert.NotNull(tail.Reload); Assert.True(tail.Reload.Succeeded);
                HullJson.Equal(reload, Serialize(tail.Reload.Projection), "reload/full-projection");
                Assert.Same(final, tail.Reload.Final);
                for (var i = 0; i < 3; i++) Assert.Same(tail.Reads[i + 1], tail.Reload.Reads[i]);
            }
            else Assert.Null(tail.Reload);
            Assert.Same(result.Plan.TailPlan!.Pairs.Single(p => p.PairPlan == final.PairPlan), tail.TailPlan);
            Assert.Same(final, result.CompletedWeaponChecks.Single(f => f.PairPlan == tail.PairPlan));
            Assert.Same(tail.PairPlan.CompletedPair, tail.CompletedPair);
            Assert.Same(tail.PairPlan.Pair, tail.Pair); Assert.Same(tail.PairPlan.Installation, tail.Installation);
            ExplanationAssertions.ReadOnly(tail.Reads);
        }
        ExplanationAssertions.ReadOnly(result.CompletedWeaponTails);
    }

    internal static void Layout(EveOrdinaryQualificationPlan plan)
    {
        var ordinal = FinalWeaponAssertions.Prefix(plan).Length;
        var spans = new List<int>();
        foreach (var tail in plan.TailPlan!.Pairs)
        {
            var final = tail.PairPlan;
            Assert.Same(final, plan.WeaponPlan!.Pairs.Single(p => p == final));
            Assert.Same(final, tail.Precondition.PairPlan);
            Assert.Equal(ordinal, final.RootOffset);
            foreach (var root in final.Roots) Assert.Same(root.Root, plan.RootPlan.Roots[ordinal++]);
            if (tail.FlightPlan is { } flight)
            {
                Assert.Same(final, flight.FinalPairPlan); Assert.Equal(ordinal, flight.RootOffset);
                foreach (var root in flight.Roots) Assert.Same(root.Root, plan.RootPlan.Roots[ordinal++]);
            }
            Assert.Equal(ordinal, tail.RootOffset);
            if (tail.Precondition.Kind == EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector)
            {
                spans.Add(ordinal); Assert.Equal(4, tail.RootCount);
                Assert.Equal(new[] { 56, 38, 161, 1795 }, tail.Roots.Select(r => r.Root.AttributeId));
                Assert.Equal(new int?[] { null, 9, 9, 101 }, tail.Roots.Select(r => r.ExpectedUnit));
            }
            else Assert.Empty(tail.Roots);
            foreach (var root in tail.Roots) Assert.Same(root.Root, plan.RootPlan.Roots[ordinal++]);
            ExplanationAssertions.ReadOnly(tail.Roots);
        }
        Assert.Equal(ordinal, plan.RootPlan.Roots.Count);
        Assert.Equal(spans, plan.RootPlan.ReloadSpans.Select(s => s.SelectorOrdinal));
        ExplanationAssertions.ReadOnly(plan.TailPlan.Pairs);
    }

    internal static void Actual(EveOrdinaryQualificationResult result)
    {
        for (var i = 0; i < result.Reads.Count; i++)
        {
            var read = result.Reads[i]; Assert.Equal(i, read.ReadIndex);
            var ordinal = read.PlanOrdinal ?? i;
            Assert.Equal(result.Plan.RootPlan.Roots[ordinal].Key, read.Key);
        }
        foreach (var tail in result.CompletedWeaponTails)
        {
            foreach (var read in tail.Final.Reads.Concat(tail.Flight?.Reads ?? []).Concat(tail.Reads))
                Assert.Same(result.Reads[read.ReadIndex], read);
        }
    }

    private static void Bits(JsonNode? expected, double actual)
        => Assert.Equal(expected!.GetValue<string>(), BitConverter.DoubleToInt64Bits(actual).ToString("x16"));
}
