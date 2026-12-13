using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public sealed record SentryTarget(double SignatureRadiusMeters, double RangeMeters,
    double TransverseSpeedMetersPerSecond, double RadiusMeters);
public sealed record SentryApplicationSource(int DroneTypeId, ModuleState State, int? EffectId,
    int Count, int RequestedActiveCount, double? EffectiveActiveCount);
public sealed record SentryFinalAttributes(double TrackingRadPerSecond, double SignatureResolutionMeters,
    double OptimalMeters, double FalloffMeters, double CycleSeconds, double DamageMultiplier,
    TurretDamage RawDamage, double DroneRadiusMeters, double CarrierRadiusMeters,
    double MaxVelocityMetersPerSecond, double BandwidthMbitPerSecond, double MaxActiveDrones,
    double HullBandwidthMbitPerSecond, IReadOnlyList<TurretAttributeSource> Provenance);
public sealed record SentryGeometry(double DroneSurfaceRangeMeters, double CentreDistanceMeters,
    double AngularSpeedRadPerSecond);
public sealed record SentryOutput(TurretDamage UnconditionedShot, TurretDamage UnconditionedHpPerSecond,
    TurretDamage ExpectedShot, TurretDamage ExpectedHpPerSecond);
public enum SentryApplicationStatus : byte
    { Available, UnsupportedFamily, Inactive, CapacityLimited, NotAdmitted, Unavailable }
public sealed record FitSentryApplicationResult(SentryApplicationStatus Status, string? UnavailableReason,
    SentryApplicationSource? Source, SentryFinalAttributes? Attributes, SentryGeometry? Geometry,
    double? RangeFactor, double? TrackingFactor, double? HitProbability, double? MeanDamageMultiplier,
    SentryOutput? PerUnit, SentryOutput? SelectedStack);

/// <summary>Stationary carrier-centre sentries; pinned native transverse geometry, not drone combat.</summary>
public static class FitSentryApplication
{
    public static FitSentryApplicationResult Compute(CompiledFit compiled, FitResult result,
        string dronePath, SentryTarget target)
    {
        FitItem? drone = null;
        foreach (var item in compiled.Items)
            if (item.Kind == ItemKind.Drone && item.Path == dronePath) { drone = item; break; }
        SentryApplicationSource? source = null;
        FitSentryApplicationResult Missing(SentryApplicationStatus status, string reason)
            => new(status, reason, source, null, null, null, null, null, null, null, null);
        if (drone is null) return Missing(SentryApplicationStatus.NotAdmitted, "selectedDroneNotAdmitted");
        var data = compiled.Data;
        var type = data.Type(drone.TypeId);
        var defaults = 0;
        int? effectId = null;
        foreach (var effect in data.TypeEffects(type))
            if (effect.IsDefault) { defaults++; effectId = effect.EffectId; }
        source = new(drone.TypeId, drone.State, defaults == 1 ? effectId : null,
            drone.DroneCount, drone.ActiveDrones, drone.ActiveDrones == 0 ? 0 : null);
        // Explicit v1 ordinary/T2 set: group100 also contains mobile and special drones.
        if (drone.TypeId is not (23525 or 23559 or 23561 or 23563 or 28209 or 28211 or 28213 or 28215)
            || !type.Published || type.CategoryId != 18 || type.GroupId != 100 || drone.Mutation is not null
            || drone.OutputKind != WeaponOutputKind.Drone || !drone.Skills.Contains(23594)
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
            || radius <= 0 || hullRadius <= 0 || velocity < 0 || cost < 0 || bandwidth < 0 || maxActive < 0
            || em < 0 || thermal < 0 || kinetic < 0 || explosive < 0)
            return Missing(SentryApplicationStatus.Unavailable, "invalidFinalAttribute");
        if (velocity > 1) return Missing(SentryApplicationStatus.Unavailable, "nonStationaryFinalSource");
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
        var surfaceRange = target.RangeMeters + hullRadius - radius;
        var centreDistance = radius + surfaceRange + target.RadiusMeters;
        var angular = target.TransverseSpeedMetersPerSecond / centreDistance;
        if (!double.IsFinite(surfaceRange) || !double.IsFinite(centreDistance) || centreDistance <= 0
            || !double.IsFinite(angular))
            return Missing(SentryApplicationStatus.Unavailable, "nonFiniteGeometry");
        var raw = TurretDamage.Channels(em, thermal, kinetic, explosive);
        // The native drone path uses the same unrestricted range/tracking and wrecking mean as turrets.
        // Reuse that arithmetic without modifying any previous endpoint or its contracts.
        var turret = new TurretFinalAttributes(tracking, resolution, optimal, falloff, cycle, damageMult, raw, []);
        var rangeFactor = FitTurretApplication.Probability(turret, new(target.SignatureRadiusMeters, surfaceRange, 0));
        var trackingFactor = FitTurretApplication.Probability(turret, new(target.SignatureRadiusMeters, 0, angular));
        var probability = rangeFactor * trackingFactor;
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
                cost, maxActive, bandwidth, provenance), new(surfaceRange, centreDistance, angular),
            rangeFactor, trackingFactor, probability, mean, unit, stack);
    }

    private static bool Finite(SentryOutput output)
        => double.IsFinite(output.UnconditionedShot.Total) && double.IsFinite(output.UnconditionedHpPerSecond.Total)
            && double.IsFinite(output.ExpectedShot.Total) && double.IsFinite(output.ExpectedHpPerSecond.Total);

    private static bool DeclaredAttack(StaticData data)
        => data.TryGetEffect(10, out var effect) && effect.Category == EffectCategory.Target && effect.IsOffensive
            && effect.DurationAttributeId == 51 && effect.RangeAttributeId == 54 && effect.FalloffAttributeId == 158
            && effect.TrackingSpeedAttributeId == 160;
}
