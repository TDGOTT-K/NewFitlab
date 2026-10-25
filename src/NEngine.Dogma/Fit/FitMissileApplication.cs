using System;
using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

public readonly record struct MissileApplicationTarget(double SignatureRadiusMeters, double SpeedMetersPerSecond);
public enum MissileApplicationStatus : byte { Available, Unsupported, Unavailable }
public enum MissileApplicationReason : byte
{
    UnsupportedSourceFamily, InactiveSource, UnloadedSource, UnsupportedFitAttributes,
    MissingFinalSourceAttribute, InvalidFinalSourceValue
}

public sealed record MissileDamageChannels(double Em, double Explosive, double Kinetic, double Thermal)
{
    public double Total => Em + Explosive + Kinetic + Thermal;
    internal MissileDamageChannels Scale(double factor)
        => new(Em * factor, Explosive * factor, Kinetic * factor, Thermal * factor);
    internal bool Valid => double.IsFinite(Total) && double.IsFinite(Em) && double.IsFinite(Explosive)
        && double.IsFinite(Kinetic) && double.IsFinite(Thermal) && Em >= 0 && Explosive >= 0
        && Kinetic >= 0 && Thermal >= 0;
}

public sealed record FitMissileApplicationValues(double ExplosionRadiusMeters, double ExplosionVelocityMetersPerSecond,
    double DamageReductionFactor, double CharacterDamageMultiplier, double CycleSeconds,
    MissileDamageChannels BaseVolley, double ApplicationFactor, MissileDamageChannels AppliedVolley,
    double AppliedDamagePerSecond);
public sealed record FitMissileApplicationResult(MissileApplicationStatus Status, MissileApplicationReason? Reason,
    FitMissileApplicationValues? Values);

/// <summary>One selected light-missile source, not whole-fit DPS, flight, target defense or sustained output.</summary>
public static class FitMissileApplication
{
    /// <summary>Reads one admitted module and one evaluation. Target has already passed boundary admission.</summary>
    public static FitMissileApplicationResult Compute(CompiledFit compiled, FitResult result, FitItem source,
        MissileApplicationTarget target)
    {
        FitMissileApplicationResult Unavailable(MissileApplicationReason reason)
            => new(MissileApplicationStatus.Unavailable, reason, null);
        FitMissileApplicationResult Unsupported()
            => new(MissileApplicationStatus.Unsupported, MissileApplicationReason.UnsupportedSourceFamily, null);
        // SDE 3503375: light launchers 509, ordinary/faction light charges 384. No rapid/T2-ammo expansion.
        if (source.GroupId != 509 || !compiled.Data.Type(source.TypeId).Published) return Unsupported();
        if (source.State < ModuleState.Active) return Unavailable(MissileApplicationReason.InactiveSource);
        if (source.Other < 0) return Unavailable(MissileApplicationReason.UnloadedSource);
        var charge = compiled.Items[source.Other];
        if (charge.GroupId != 384 || !compiled.Data.Type(charge.TypeId).Published
            || source.OutputKind != WeaponOutputKind.Missile) return Unsupported();
        foreach (var issue in result.Issues)
            if (issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                return Unavailable(MissileApplicationReason.UnsupportedFitAttributes);
        if (!result.Items.TryGetValue(source.Path!, out var moduleValues)
            || !result.Items.TryGetValue(charge.Path!, out var chargeValues)
            || !result.Items.TryGetValue("char", out var characterValues)
            || !moduleValues.TryGetValue(51, out var milliseconds)
            || !characterValues.TryGetValue(212, out var multiplier)
            || !chargeValues.TryGetValue(654, out var radius)
            || !chargeValues.TryGetValue(653, out var velocity)
            || !chargeValues.TryGetValue(1353, out var reduction))
            return Unavailable(MissileApplicationReason.MissingFinalSourceAttribute);
        var cycle = milliseconds / 1000;
        // Same final damage channels and separate character scalar as FitStats.MissileOutput (#68).
        // A damage channel absent from this admitted charge is genuinely zero, not an unavailable source.
        var damage = new MissileDamageChannels(chargeValues.GetValueOrDefault(114), chargeValues.GetValueOrDefault(116),
            chargeValues.GetValueOrDefault(117), chargeValues.GetValueOrDefault(118)).Scale(multiplier);
        if (!Positive(radius) || !Positive(velocity) || !Positive(reduction) || !Positive(multiplier)
            || !Positive(cycle) || !damage.Valid || damage.Total <= 0)
            return Unavailable(MissileApplicationReason.InvalidFinalSourceValue);
        var factor = MissileApplicationMath.Factor(radius, velocity, reduction,
            target.SignatureRadiusMeters, target.SpeedMetersPerSecond);
        var applied = damage.Scale(factor);
        var rate = applied.Total / cycle;
        if (!double.IsFinite(factor) || factor < 0 || factor > 1 || !applied.Valid || !double.IsFinite(rate))
            return Unavailable(MissileApplicationReason.InvalidFinalSourceValue);
        return new(MissileApplicationStatus.Available, null,
            new(radius, velocity, reduction, multiplier, cycle, damage, factor, applied, rate));
    }

    private static bool Positive(double value) => double.IsFinite(value) && value > 0;
}
