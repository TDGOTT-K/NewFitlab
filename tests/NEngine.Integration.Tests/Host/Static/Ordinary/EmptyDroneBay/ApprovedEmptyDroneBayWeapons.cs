using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;

internal static class ApprovedEmptyDroneBayWeapons
{
    internal static void Check(JsonObject weapons, EveOrdinaryQualificationResult result)
    {
        Assert.Equal(weapons.Select(w => w.Key), result.CompletedWeaponTails.Select(t => t.Installation.InstanceId));
        Assert.Equal(weapons.Count, result.CompletedWeaponChecks.Count); Assert.Single(result.CompletedMissileFlights);
        foreach (var tail in result.CompletedWeaponTails)
        {
            var expected = weapons[tail.Installation.InstanceId]!; var final = tail.Final;
            Bits(expected["CycleSeconds"], final.CycleSeconds); Bits(expected["VolleyDamage"], final.VolleyDamage);
            Bits(expected["NominalDps"], tail.NominalDps);
            var components = new[] { "em", "explosive", "kinetic", "thermal" };
            for (var i = 0; i < components.Length; i++)
                Bits(expected["Components"]![components[i]], final.Components[i]);
            if (final.Turret is { } turret)
            {
                Assert.Null(final.Missile); Assert.Null(tail.Flight);
                var fields = expected["Turret"]!; var settings = fields["Settings"]!;
                Bits(fields["OptimalMeters"], turret.OptimalRange); Bits(settings["Tracking"], turret.Tracking);
                Bits(settings["SignatureResolutionMeters"], turret.SignatureResolution);
                Bits(settings["FalloffMeters"], turret.Falloff);
            }
            else
            {
                var missile = Assert.IsType<EveOrdinaryMissileParameters>(final.Missile);
                var application = expected["MissileApplication"]!;
                Bits(application["ExplosionRadiusMeters"], missile.ExplosionRadius);
                Bits(application["ExplosionVelocityMetersPerSecond"], missile.ExplosionVelocity);
                Bits(application["ReductionExponent"], missile.DamageReductionFactor);
                var flight = Assert.IsType<EveOrdinaryCompletedMissileFlight>(tail.Flight);
                var fields = expected["MissileFlight"]!;
                Bits(fields["SpeedMetersPerSecond"], flight.SpeedMetersPerSecond);
                Bits(fields["LifetimeSeconds"], flight.LifetimeSeconds); Bits(fields["Hitpoints"], flight.HitPoints);
                Bits(fields["SignatureRadiusMeters"], flight.SignatureRadiusMeters);
                Bits(fields["NominalPathMeters"], flight.NominalPath.Value); Assert.Same(final, flight.FinalWeapon);
            }
            Assert.Equal(expected["ReloadUnsupportedReason"]?.GetValue<string>(), tail.Reason);
            if (expected["Reload"] is { } reload)
            {
                Assert.NotNull(tail.Reload); Assert.True(tail.Reload.Succeeded);
                var projection = tail.Reload.Projection!;
                Assert.Equal(reload.AsObject().Select(p => p.Key), projection.GetType().GetProperties()
                    .Select(p => p.Name));
                foreach (var (key, value) in reload.AsObject())
                {
                    var property = projection.GetType().GetProperty(key); Assert.NotNull(property);
                    var actual = property.GetValue(projection);
                    if (value is null) Assert.Null(actual);
                    else if (actual is double number) Bits(value, number);
                    else Assert.Equal(value.ToJsonString(), System.Text.Json.JsonSerializer.Serialize(actual));
                }
                Assert.Same(final, tail.Reload.Final);
                for (var i = 0; i < 3; i++) Assert.Same(tail.Reads[i + 1], tail.Reload.Reads[i]);
            }
            else Assert.Null(tail.Reload);
            Assert.Same(final, result.CompletedWeaponChecks.Single(f => f.PairPlan == tail.PairPlan));
            Assert.Same(tail.TailPlan, result.Plan.TailPlan!.Pairs.Single(p => p.PairPlan == tail.PairPlan));
        }
    }
    private static void Bits(JsonNode? expected, double actual) => ApprovedEmptyDroneBayChecks.Bits(expected, actual);
}
