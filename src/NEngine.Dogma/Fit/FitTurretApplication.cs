using System;
using System.Collections.Generic;
using NEngine.Data;
using NEngine.Kernel.Determinism;

namespace NEngine.Dogma.Fit;

public sealed record TurretTarget(double SignatureRadiusMeters, double RangeMeters, double AngularSpeedRadPerSecond);
public sealed record TurretDamage(double Em, double Thermal, double Kinetic, double Explosive, double Total)
{
    internal static TurretDamage Channels(double em, double thermal, double kinetic, double explosive)
        => new(em, thermal, kinetic, explosive, em + thermal + kinetic + explosive);
    internal TurretDamage Scale(double factor) => Channels(Em * factor, Thermal * factor,
        Kinetic * factor, Explosive * factor);
}
public sealed record TurretAttributeSource(string Path, int AttributeId, double Value, string Origin);
public sealed record TurretFinalAttributes(double TrackingRadPerSecond, double SignatureResolutionMeters,
    double OptimalMeters, double FalloffMeters, double CycleSeconds, double DamageMultiplier,
    TurretDamage ChargeDamage, IReadOnlyList<TurretAttributeSource> Provenance);
public sealed record TurretApplicationSource(int ModuleTypeId, int? ChargeTypeId, ModuleState State, int? EffectId);
public enum TurretApplicationStatus : byte
    { Available, UnsupportedFamily, Inactive, Unloaded, NotAdmitted, Unavailable }
public enum TurretApplicationFamilies : byte { Projectile, ProjectileAndHybrid, Conventional }
public sealed record FitTurretApplicationResult(TurretApplicationStatus Status, string? UnavailableReason,
    TurretApplicationSource? Source, TurretFinalAttributes? Attributes, double? HitProbability,
    double? MeanDamageMultiplier, TurretDamage? ExpectedShot, TurretDamage? ExpectedHpPerSecond);

/// <summary>Selected conventional turret initial-cycle mean; no runtime or target geometry.</summary>
public static class FitTurretApplication
{
    public static FitTurretApplicationResult Compute(CompiledFit compiled, FitResult result,
        string modulePath, TurretTarget target,
        TurretApplicationFamilies families = TurretApplicationFamilies.Projectile)
    {
        FitItem? module = null;
        foreach (var item in compiled.Items)
            if (item.Kind == ItemKind.Module && item.Path == modulePath) { module = item; break; }
        TurretApplicationSource? source = null;
        FitTurretApplicationResult Missing(TurretApplicationStatus status, string reason)
            => new(status, reason, source, null, null, null, null, null);
        if (module is null) return Missing(TurretApplicationStatus.NotAdmitted, "selectedModuleNotAdmitted");
        var data = compiled.Data;
        var type = data.Type(module.TypeId);
        var charge = module.Other < 0 ? null : compiled.Items[module.Other];
        var defaultCount = 0;
        int? defaultEffect = null;
        foreach (var effect in data.TypeEffects(type))
            if (effect.IsDefault) { defaultEffect = effect.EffectId; defaultCount++; }
        source = new(module.TypeId, charge?.TypeId, module.State, defaultCount == 1 ? defaultEffect : null);
        var hybrid = type.GroupId == 74 && families is TurretApplicationFamilies.ProjectileAndHybrid
            or TurretApplicationFamilies.Conventional;
        var energy = type.GroupId == 53 && families == TurretApplicationFamilies.Conventional;
        if (!type.Published || type.CategoryId != 7 || (type.GroupId != 55 && !hybrid && !energy)
            || module.OutputKind != WeaponOutputKind.Turret || !HasEffect(data, type, 42, false)
            || defaultCount != 1 || !HasEffect(data, type, energy ? 10 : 34, true))
            return Missing(TurretApplicationStatus.UnsupportedFamily, "unsupportedModuleFamily");
        if (module.State < ModuleState.Active) return Missing(TurretApplicationStatus.Inactive, "sourceInactive");
        if (charge is null) return Missing(TurretApplicationStatus.Unloaded, "noAdmittedLoadedCharge");
        var chargeType = data.Type(charge.TypeId);
        var supportedCharge = energy ? chargeType.GroupId is 86 or 374 or 375
            : hybrid ? chargeType.GroupId is 85 or 373 or 377
            : chargeType.GroupId is 83 or 372 or 373;
        if (!chargeType.Published || chargeType.CategoryId != 8 || !supportedCharge
            || !FitCharges.DeclaredCompatible(data, type, chargeType))
            return Missing(TurretApplicationStatus.UnsupportedFamily, "unsupportedChargeFamily");
        // An unsupported static modifier anywhere in the fit may affect this selected source.
        foreach (var issue in result.Issues)
            if (issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                return Missing(TurretApplicationStatus.Unavailable, "incompleteFitAttributes");
        if (!result.Items.TryGetValue(modulePath, out var values)
            || !result.Items.TryGetValue(charge.Path!, out var chargeValues))
            return Missing(TurretApplicationStatus.Unavailable, "missingFinalAttributes");
        var provenance = new List<TurretAttributeSource>();
        bool Read(string path, Dictionary<int, double> attributes, int id, out double value)
        {
            if (!attributes.TryGetValue(id, out value) || !double.IsFinite(value)) return false;
            provenance.Add(new(path, id, value, "finalAttribute"));
            return true;
        }
        if (!Read(modulePath, values, 160, out var tracking)
            || !Read(modulePath, values, 620, out var resolution)
            || !Read(modulePath, values, 54, out var optimal)
            || !Read(modulePath, values, 158, out var falloff)
            || !Read(modulePath, values, 51, out var cycleMs)
            || !Read(modulePath, values, 64, out var damageMult))
            return Missing(TurretApplicationStatus.Unavailable, "missingFinalModuleAttribute");
        bool Damage(int id, out double value)
        {
            if (chargeValues.ContainsKey(id)) return Read(charge.Path!, chargeValues, id, out value);
            // Sparse zero channels are explicit SDE defaults, not a missing-final-value fallback.
            if (!data.TryGetTypeAttribute(chargeType, id, out _) && data.TryGetAttribute(id, out var definition)
                && definition.DefaultValue == 0)
            {
                value = 0; provenance.Add(new(charge.Path!, id, value, "sdeDefault")); return true;
            }
            value = 0; return false;
        }
        if (!Damage(114, out var em) || !Damage(118, out var thermal)
            || !Damage(117, out var kinetic) || !Damage(116, out var explosive))
            return Missing(TurretApplicationStatus.Unavailable, "missingFinalChargeAttribute");
        var cycle = cycleMs / 1000;
        if (tracking <= 0 || resolution <= 0 || optimal < 0 || falloff < 0 || cycle <= 0 || damageMult <= 0
            || em < 0 || thermal < 0 || kinetic < 0 || explosive < 0)
            return Missing(TurretApplicationStatus.Unavailable, "invalidFinalAttribute");
        var raw = TurretDamage.Channels(em, thermal, kinetic, explosive);
        var attributes = new TurretFinalAttributes(tracking, resolution, optimal, falloff, cycle,
            damageMult, raw, provenance);
        var probability = Probability(attributes, target);
        var mean = MeanMultiplier(probability);
        var shot = raw.Scale(damageMult).Scale(mean);
        var rate = shot.Scale(1 / cycle);
        if (!double.IsFinite(raw.Total) || !double.IsFinite(shot.Total) || !double.IsFinite(rate.Total))
            return Missing(TurretApplicationStatus.Unavailable, "nonFiniteProjection");
        return new(TurretApplicationStatus.Available, null, source, attributes, probability, mean, shot, rate);
    }

    private static bool HasEffect(StaticData data, in TypeRow type, int id, bool requireDefault)
    {
        foreach (var effect in data.TypeEffects(type))
            if (effect.EffectId == id && (!requireDefault || effect.IsDefault)) return true;
        return false;
    }

    /// <summary>Pinned Pyfa range factor (unrestricted), multiplied by explicit angular tracking factor.</summary>
    public static double Probability(TurretFinalAttributes attributes, TurretTarget target)
    {
        var rangeFactor = 1.0;
        if (target.RangeMeters > attributes.OptimalMeters)
        {
            rangeFactor = attributes.FalloffMeters == 0 ? 0
                : HalfPowerSquare((target.RangeMeters - attributes.OptimalMeters) / attributes.FalloffMeters);
        }
        var trackingFactor = 1.0;
        if (attributes.TrackingRadPerSecond <= 0 || target.SignatureRadiusMeters <= 0) trackingFactor = 0;
        else if (target.AngularSpeedRadPerSecond > 0)
        {
            var ratio = target.AngularSpeedRadPerSecond / target.SignatureRadiusMeters
                * (attributes.SignatureResolutionMeters / attributes.TrackingRadPerSecond);
            trackingFactor = HalfPowerSquare(ratio);
        }
        return rangeFactor * trackingFactor;
    }

    private static double HalfPowerSquare(double value)
        => double.IsPositiveInfinity(value) ? 0 : DetMath.Pow(0.5, value * value);

    /// <summary>Pinned reference mean includes the wrecking tail and deliberately exceeds one at p=1.</summary>
    public static double MeanMultiplier(double probability)
    {
        var wrecking = Math.Min(probability, 0.01);
        var normal = probability - wrecking;
        return wrecking * 3 + (normal > 0 ? normal * ((0.01 + probability) / 2 + 0.49) : 0);
    }
}
