using System;
using System.Collections.Generic;
using NEngine.Data;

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

/// <summary>One selected missile source, not whole-fit DPS, flight, target defense or sustained output.</summary>
public static class FitMissileApplication
{
    /// <summary>Reads one admitted module and one evaluation. Target has already passed boundary admission.</summary>
    public static FitMissileApplicationResult Compute(CompiledFit compiled, FitResult result, FitItem source,
        MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: false, heavy: false);

    /// <summary>V2 adds conventional rockets; V1 and the shared application arithmetic are unchanged.</summary>
    public static FitMissileApplicationResult ComputeWithRockets(CompiledFit compiled, FitResult result, FitItem source,
        MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: false);

    /// <summary>V3 adds conventional heavy missiles with native-supported ordinary/faction/advanced charges.</summary>
    public static FitMissileApplicationResult ComputeWithHeavyMissiles(CompiledFit compiled, FitResult result,
        FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true);

    /// <summary>V4 adds conventional heavy-assault missiles; older version eligibility remains unchanged.</summary>
    public static FitMissileApplicationResult ComputeWithHeavyAssaultMissiles(CompiledFit compiled, FitResult result,
        FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true);

    /// <summary>V5 adds conventional cruise missiles; no older version or reference arithmetic changes.</summary>
    public static FitMissileApplicationResult ComputeWithCruiseMissiles(CompiledFit compiled, FitResult result,
        FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true, cruise: true);

    /// <summary>V6 adds conventional torpedoes; older family admission and shared arithmetic are unchanged.</summary>
    public static FitMissileApplicationResult ComputeWithTorpedoes(CompiledFit compiled, FitResult result,
        FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true,
            cruise: true, torpedoes: true);

    /// <summary>V7 adds rapid light/heavy initial-cycle sources, not reload-inclusive or sustained DPS.</summary>
    public static FitMissileApplicationResult ComputeWithRapidMissiles(CompiledFit compiled, FitResult result,
        FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true,
            cruise: true, torpedoes: true, rapid: true);

    /// <summary>V8 adds compatible conventional advanced-light sources; V1-V7 eligibility is unchanged.</summary>
    public static FitMissileApplicationResult ComputeWithAdvancedLightMissiles(CompiledFit compiled, FitResult result,
        FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true,
            cruise: true, torpedoes: true, rapid: true, advancedLight: true);

    /// <summary>V9 adds conventional auto-targeting light impact only, not acquisition or flight.</summary>
    public static FitMissileApplicationResult ComputeWithAutoTargetingLightMissiles(CompiledFit compiled,
        FitResult result, FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true,
            cruise: true, torpedoes: true, rapid: true, advancedLight: true, autoLight: true);

    /// <summary>V10 adds conventional heavy FoF successful-impact output; no acquisition or flight.</summary>
    public static FitMissileApplicationResult ComputeWithAutoTargetingHeavyMissiles(CompiledFit compiled,
        FitResult result, FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true,
            cruise: true, torpedoes: true, rapid: true, advancedLight: true, autoLight: true, autoHeavy: true);

    /// <summary>V11 adds conventional cruise FoF impact only; earlier contracts and arithmetic are unchanged.</summary>
    public static FitMissileApplicationResult ComputeWithAutoTargetingCruiseMissiles(CompiledFit compiled,
        FitResult result, FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true,
            cruise: true, torpedoes: true, rapid: true, advancedLight: true, autoLight: true, autoHeavy: true,
            autoCruise: true);

    /// <summary>V12 adds rapid-light FoF initial impact, not acquisition, reload or sustained output.</summary>
    public static FitMissileApplicationResult ComputeWithRapidAutoTargetingLightMissiles(CompiledFit compiled,
        FitResult result, FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true,
            cruise: true, torpedoes: true, rapid: true, advancedLight: true, autoLight: true, autoHeavy: true,
            autoCruise: true, rapidAutoLight: true);

    /// <summary>V13 adds rapid-heavy FoF initial impact; no reload, sustainability or targeting model.</summary>
    public static FitMissileApplicationResult ComputeWithRapidAutoTargetingHeavyMissiles(CompiledFit compiled,
        FitResult result, FitItem source, MissileApplicationTarget target)
        => Compute(compiled, result, source, target, rockets: true, heavy: true, heavyAssault: true,
            cruise: true, torpedoes: true, rapid: true, advancedLight: true, autoLight: true, autoHeavy: true,
            autoCruise: true, rapidAutoLight: true, rapidAutoHeavy: true);

    private static FitMissileApplicationResult Compute(CompiledFit compiled, FitResult result, FitItem source,
        MissileApplicationTarget target, bool rockets, bool heavy, bool heavyAssault = false, bool cruise = false,
        bool torpedoes = false, bool rapid = false, bool advancedLight = false, bool autoLight = false,
        bool autoHeavy = false, bool autoCruise = false, bool rapidAutoLight = false, bool rapidAutoHeavy = false)
    {
        FitMissileApplicationResult Unavailable(MissileApplicationReason reason)
            => new(MissileApplicationStatus.Unavailable, reason, null);
        FitMissileApplicationResult Unsupported()
            => new(MissileApplicationStatus.Unsupported, MissileApplicationReason.UnsupportedSourceFamily, null);
        // Each version extends only explicitly declared families; the light-only V1 admission stays unchanged.
        if ((source.GroupId != 509 && !(rockets && ConventionalLauncher(compiled.Data, source, 507))
                && !(heavy && ConventionalLauncher(compiled.Data, source, 510))
                && !(heavyAssault && ConventionalLauncher(compiled.Data, source, 771))
                && !(cruise && ConventionalLauncher(compiled.Data, source, 506))
                && !(torpedoes && ConventionalLauncher(compiled.Data, source, 508))
                && !(rapid && (ConventionalLauncher(compiled.Data, source, 511)
                    || ConventionalLauncher(compiled.Data, source, 1245))))
            || !compiled.Data.Type(source.TypeId).Published) return Unsupported();
        if (source.State < ModuleState.Active) return Unavailable(MissileApplicationReason.InactiveSource);
        if (source.Other < 0) return Unavailable(MissileApplicationReason.UnloadedSource);
        var charge = compiled.Items[source.Other];
        var supportedCharge = source.GroupId switch
        {
            509 => charge.GroupId == 384 || (advancedLight && ConventionalLauncher(compiled.Data, source, 509)
                && ConventionalCharge(compiled.Data, source, charge, 384, 653))
                || (autoLight && AutoTargetingCharge(compiled.Data, source, charge, 509, 394)),
            507 => ConventionalCharge(compiled.Data, source, charge, 387, 648),
            510 => ConventionalCharge(compiled.Data, source, charge, 385, 655)
                || (autoHeavy && AutoTargetingCharge(compiled.Data, source, charge, 510, 395)),
            771 => ConventionalCharge(compiled.Data, source, charge, 772, 654),
            506 => ConventionalCharge(compiled.Data, source, charge, 386, 656)
                || (autoCruise && AutoTargetingCharge(compiled.Data, source, charge, 506, 396)),
            508 => ConventionalCharge(compiled.Data, source, charge, 89, 657),
            // Only these rapid branches use the charge's declared NORMAL launcher group.
            511 => ConventionalCharge(compiled.Data, source, charge, 384, 653, mappedLauncherGroup: 509)
                || (rapidAutoLight && AutoTargetingCharge(compiled.Data, source, charge, 511, 394,
                    mappedLauncherGroup: 509)),
            1245 => ConventionalCharge(compiled.Data, source, charge, 385, 655, mappedLauncherGroup: 510)
                || (rapidAutoHeavy && AutoTargetingCharge(compiled.Data, source, charge, 1245, 395,
                    mappedLauncherGroup: 510)),
            _ => false,
        };
        if (!supportedCharge
            || !compiled.Data.Type(charge.TypeId).Published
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

    private static bool AutoTargetingCharge(StaticData data, FitItem source, FitItem charge,
        int launcherFamily, int chargeFamily, int? mappedLauncherGroup = null)
    {
        ref readonly var launcher = ref data.Type(source.TypeId);
        ref readonly var type = ref data.Type(charge.TypeId);
        // FoF uses ACTIVE104, not the ordinary/advanced TARGET9 declaration. No target selection is inferred.
        return ConventionalLauncher(data, source, launcherFamily)
            && type.CategoryId == 8 && type.GroupId == chargeFamily
            && DefaultEffect(data, type, 104)
            && data.Effect(104) is { Category: EffectCategory.Active, DurationAttributeId: -1,
                DischargeAttributeId: -1, RangeAttributeId: -1, FalloffAttributeId: -1 }
            && data.TryGetTypeAttribute(type, 137, out var launcherGroup)
            && launcherGroup == (mappedLauncherGroup ?? launcherFamily)
            && FitCharges.DeclaredCompatible(data, launcher, type);
    }

    private static bool ConventionalLauncher(StaticData data, FitItem source, int group)
    {
        ref readonly var type = ref data.Type(source.TypeId);
        return type.CategoryId == 7 && type.GroupId == group && DefaultEffect(data, type, 101)
            && data.Effect(101) is { Category: EffectCategory.Active, DurationAttributeId: 51,
                DischargeAttributeId: 6, RangeAttributeId: -1, FalloffAttributeId: -1 };
    }

    private static bool ConventionalCharge(StaticData data, FitItem source, FitItem charge, int ordinary, int advanced,
        int? mappedLauncherGroup = null)
    {
        ref readonly var launcher = ref data.Type(source.TypeId);
        ref readonly var type = ref data.Type(charge.TypeId);
        return type.CategoryId == 8 && (type.GroupId == ordinary || type.GroupId == advanced)
            && DefaultEffect(data, type, 9)
            && data.Effect(9) is { Category: EffectCategory.Target, DurationAttributeId: -1,
                DischargeAttributeId: -1, RangeAttributeId: -1, FalloffAttributeId: -1 }
            && data.TryGetTypeAttribute(type, 137, out var launcherGroup)
            && launcherGroup == (mappedLauncherGroup ?? launcher.GroupId)
            && FitCharges.DeclaredCompatible(data, launcher, type);
    }

    private static bool DefaultEffect(StaticData data, in TypeRow type, int id)
    {
        var found = false;
        foreach (var effect in data.TypeEffects(type))
            if (effect.IsDefault)
            {
                if (effect.EffectId != id) return false;
                found = true;
            }
        return found;
    }
}
