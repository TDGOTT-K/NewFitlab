using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public enum MobileDroneGraphMode : byte { Auto, FollowAttacker, FollowTarget }
public sealed record MobileDroneAttacker(double SpeedMetersPerSecond, double AngleDegrees);
public sealed record MobileDroneTarget(double SignatureRadiusMeters, double RangeMeters,
    double SpeedMetersPerSecond, double AngleDegrees, double RadiusMeters);
public sealed record MobileDroneGeometry(double DroneSurfaceRangeMeters, double CentreDistanceMeters,
    double EffectiveDroneSpeedMetersPerSecond, double AngularSpeedRadPerSecond);
public sealed record FitMobileDroneApplicationResult(SentryApplicationStatus Status, string? UnavailableReason,
    SentryApplicationSource? Source, SentryFinalAttributes? Attributes, string? Branch, MobileDroneGeometry? Geometry,
    double? RangeFactor, double? TrackingFactor, double? HitProbability, double? MeanDamageMultiplier,
    SentryOutput? PerUnit, SentryOutput? SelectedStack);

/// <summary>Pinned mobile-drone graph assumptions, NOT simulated pursuit, orbit or runtime outcomes.</summary>
public static class FitMobileDroneApplication
{
    public static FitMobileDroneApplicationResult Compute(CompiledFit compiled, FitResult result,
        string dronePath, MobileDroneGraphMode mode, MobileDroneAttacker attacker, MobileDroneTarget target)
    {
        FitItem? drone = null;
        foreach (var item in compiled.Items)
            if (item.Kind == ItemKind.Drone && item.Path == dronePath) { drone = item; break; }
        SentryApplicationSource? source = null;
        FitMobileDroneApplicationResult Missing(SentryApplicationStatus status, string reason)
            => new(status, reason, source, null, null, null, null, null, null, null, null, null);
        if (drone is null) return Missing(SentryApplicationStatus.NotAdmitted, "selectedDroneNotAdmitted");
        var data = compiled.Data;
        var type = data.Type(drone.TypeId);
        var defaults = 0;
        int? effectId = null;
        foreach (var effect in data.TypeEffects(type))
            if (effect.IsDefault) { defaults++; effectId = effect.EffectId; }
        source = new(drone.TypeId, drone.State, defaults == 1 ? effectId : null,
            drone.DroneCount, drone.ActiveDrones, drone.ActiveDrones == 0 ? 0 : null);
        // Bind each captured identity to its declared size skill, not merely any combat-drone skill.
        var sizeSkill = drone.TypeId switch
        {
            2203 or 2205 or 2454 or 2456 or 2464 or 2466 or 2486 or 2488 => 24241,
            2173 or 2175 or 2183 or 2185 or 15508 or 15510 or 21638 or 21640 => 33699,
            1201 or 2193 or 2195 or 2436 or 2444 or 2446 or 2476 or 2478 => 3441,
            _ => 0,
        };
        if (sizeSkill == 0
            || !type.Published || type.CategoryId != 18 || type.GroupId != 100 || drone.Mutation is not null
            || drone.OutputKind != WeaponOutputKind.Drone || !drone.Skills.Contains(sizeSkill)
            || defaults != 1 || effectId != 10 || !DeclaredAttack(data))
            return Missing(SentryApplicationStatus.UnsupportedFamily, "unsupportedDroneFamily");
        if (drone.ActiveDrones == 0) return Missing(SentryApplicationStatus.Inactive, "sourceInactive");
        foreach (var issue in result.Issues)
            if (issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                return Missing(SentryApplicationStatus.Unavailable, "incompleteFitAttributes");
        if (!result.Items.TryGetValue(dronePath, out var values)
            || !result.Items.TryGetValue("ship", out var hull) || !result.Items.TryGetValue("char", out var character))
            return Missing(SentryApplicationStatus.Unavailable, "missingFinalAttributes");
        var provenance = new List<TurretAttributeSource>();
        bool Read(string path, Dictionary<int, double> attributes, int id, out double value)
        {
            if (!attributes.TryGetValue(id, out value) || !double.IsFinite(value)) return false;
            provenance.Add(new(path, id, value, "finalAttribute"));
            return true;
        }
        if (!Read(dronePath, values, 160, out var tracking) || !Read(dronePath, values, 620, out var resolution)
            || !Read(dronePath, values, 54, out var optimal) || !Read(dronePath, values, 158, out var falloff)
            || !Read(dronePath, values, 51, out var cycleMs) || !Read(dronePath, values, 64, out var damageMult)
            || !Read(dronePath, values, 162, out var radius) || !Read(dronePath, values, 37, out var velocity)
            || !Read(dronePath, values, 1272, out var cost) || !Read("ship", hull, 162, out var hullRadius)
            || !Read("char", character, 352, out var maxActive))
            return Missing(SentryApplicationStatus.Unavailable, "missingFinalSourceAttribute");
        var hullType = data.Type(compiled.Items[1].TypeId);
        bool Defaulted(string path, Dictionary<int, double> attributes, TypeRow own, int id, out double value)
        {
            if (attributes.ContainsKey(id)) return Read(path, attributes, id, out value);
            if (!data.TryGetTypeAttribute(own, id, out _) && data.TryGetAttribute(id, out var definition)
                && definition.DefaultValue == 0)
            {
                value = 0; provenance.Add(new(path, id, 0, "sdeDefault")); return true;
            }
            value = 0; return false;
        }
        if (!Defaulted("ship", hull, hullType, 1271, out var bandwidth)
            || !Defaulted(dronePath, values, type, 114, out var em)
            || !Defaulted(dronePath, values, type, 118, out var thermal)
            || !Defaulted(dronePath, values, type, 117, out var kinetic)
            || !Defaulted(dronePath, values, type, 116, out var explosive))
            return Missing(SentryApplicationStatus.Unavailable, "missingFinalDamageOrCapacity");
        var cycle = cycleMs / 1000;
        if (tracking <= 0 || resolution <= 0 || optimal < 0 || falloff < 0 || cycle <= 0 || damageMult <= 0
            || radius <= 0 || hullRadius <= 0 || velocity <= 1 || cost < 0 || bandwidth < 0 || maxActive < 0
            || em < 0 || thermal < 0 || kinetic < 0 || explosive < 0)
            return Missing(SentryApplicationStatus.Unavailable, "invalidFinalAttribute");
        var capacity = new FitDroneCapacity(maxActive, bandwidth);
        var count = 0.0;
        foreach (var item in compiled.Items)
        {
            if (item.OutputKind != WeaponOutputKind.Drone || item.ActiveDrones == 0) continue;
            if (!result.Items.TryGetValue(item.Path!, out var attributes)
                || !attributes.TryGetValue(1272, out var bandwidthCost) || !double.IsFinite(bandwidthCost)
                || bandwidthCost < 0)
                return Missing(SentryApplicationStatus.Unavailable, "missingFinalAllocationAttribute");
            count = capacity.Take(item.ActiveDrones, bandwidthCost);
            if (item.Index == drone.Index) break;
        }
        source = source with { EffectiveActiveCount = count };
        if (!double.IsFinite(count) || count < 0)
            return Missing(SentryApplicationStatus.Unavailable, "invalidFinalAllocation");
        if (count == 0) return Missing(SentryApplicationStatus.CapacityLimited, "noEffectiveActiveDrones");
        var raw = TurretDamage.Channels(em, thermal, kinetic, explosive);
        MobileDroneGeometry? geometry = null;
        double? rangeFactor = null;
        double? trackingFactor = null;
        var probability = 1.0;
        var catchUp = mode == MobileDroneGraphMode.FollowTarget
            || mode == MobileDroneGraphMode.Auto && velocity >= target.SpeedMetersPerSecond;
        if (!catchUp)
        {
            var surface = target.RangeMeters + hullRadius - radius;
            var centre = radius + surface + target.RadiusMeters;
            var speed = Math.Min(attacker.SpeedMetersPerSecond, velocity);
            // Static fitting geometry only. No rule/runtime or shared turret arithmetic is changed.
            var transverse = Math.Abs(speed * Math.Sin(attacker.AngleDegrees * Math.PI / 180)
                - target.SpeedMetersPerSecond * Math.Sin(target.AngleDegrees * Math.PI / 180));
            var angular = transverse / centre;
            if (!double.IsFinite(surface) || !double.IsFinite(centre) || centre <= 0 || !double.IsFinite(angular))
                return Missing(SentryApplicationStatus.Unavailable, "nonFiniteGeometry");
            geometry = new(surface, centre, speed, angular);
            var turret = new TurretFinalAttributes(tracking, resolution, optimal, falloff, cycle, damageMult, raw, []);
            rangeFactor = FitTurretApplication.Probability(turret, new(target.SignatureRadiusMeters, surface, 0));
            trackingFactor = FitTurretApplication.Probability(turret, new(target.SignatureRadiusMeters, 0, angular));
            probability = rangeFactor.Value * trackingFactor.Value;
        }
        var mean = FitTurretApplication.MeanMultiplier(probability);
        var shot = raw.Scale(damageMult);
        SentryOutput Output(double quantity)
        {
            var unconditioned = shot.Scale(quantity);
            var expected = unconditioned.Scale(mean);
            return new(unconditioned, unconditioned.Scale(1 / cycle), expected, expected.Scale(1 / cycle));
        }
        var unit = Output(1);
        var stack = Output(count);
        if (!double.IsFinite(raw.Total) || !Finite(unit) || !Finite(stack))
            return Missing(SentryApplicationStatus.Unavailable, "nonFiniteProjection");
        return new(SentryApplicationStatus.Available, null, source,
            new(tracking, resolution, optimal, falloff, cycle, damageMult, raw, radius, hullRadius, velocity,
                cost, maxActive, bandwidth, provenance), catchUp ? "catchUpAssumption" : "carrierCentreTracking",
            geometry, rangeFactor, trackingFactor, probability, mean, unit, stack);
    }

    private static bool Finite(SentryOutput output)
        => double.IsFinite(output.UnconditionedShot.Total) && double.IsFinite(output.UnconditionedHpPerSecond.Total)
            && double.IsFinite(output.ExpectedShot.Total) && double.IsFinite(output.ExpectedHpPerSecond.Total);

    private static bool DeclaredAttack(StaticData data)
        => data.TryGetEffect(10, out var effect) && effect.Category == EffectCategory.Target && effect.IsOffensive
            && effect.DurationAttributeId == 51 && effect.RangeAttributeId == 54 && effect.FalloffAttributeId == 158
            && effect.TrackingSpeedAttributeId == 160;
}
