using System;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public enum FighterPrimaryError : byte
{
    SourceNotFound, UnsupportedFighterFamily, UnsupportedPrimaryEffect, UnsupportedEffectMetadata,
    ActiveStateNotSupported, InvalidMemberCount, UnsupportedUnits, MissingFinalAttribute,
    InvalidFinalAttribute, UnresolvedFit,
}

public sealed record FitFighterDamage(double Em, double Thermal, double Kinetic, double Explosive);
public sealed record FitFighterPrimaryProjection(string Path, int TypeId, int EffectId,
    int MemberCount, int MaximumMembers, FitFighterDamage PerMemberDamage,
    double PerMemberVolleyHp, double CycleSeconds, double NominalVolleyHp, double NominalDpsHpPerSecond);
public sealed record FitFighterPrimaryResult(FighterPrimaryError? Error, FitFighterPrimaryProjection? Source);

/// <summary>One fitted light Attack-M capability, before launch, ability selection or target application.</summary>
public static class FitFighterPrimary
{
    public const int EffectId = 6465;

    /// <summary>Reads the same final slots as fit.evaluate. Never changes drone or total output.</summary>
    public static FitFighterPrimaryResult Compute(CompiledFit compiled, FitResult result, int groupIndex)
    {
        var path = FormattableString.Invariant($"drone:{groupIndex}");
        FitItem? selected = null;
        foreach (var item in compiled.Items)
            if (item.Kind == ItemKind.Drone && item.Path == path) selected = item;
        if (selected is not { } source) return Failure(FighterPrimaryError.SourceNotFound);
        ref readonly var type = ref compiled.Data.Type(source.TypeId);
        // Standup, support, heavy and the separate missile/bomb/rocket families are not interchangeable.
        if (!type.Published || type.CategoryId != 87 || type.GroupId != 1652)
            return Failure(FighterPrimaryError.UnsupportedFighterFamily);
        var hasPrimary = false;
        foreach (var effect in compiled.Data.TypeEffects(type))
            if (effect.EffectId == EffectId) hasPrimary = true;
        if (!hasPrimary) return Failure(FighterPrimaryError.UnsupportedPrimaryEffect);
        if (!compiled.Data.TryGetEffect(EffectId, out var primary) || primary.Category != EffectCategory.Target
            || primary.DurationAttributeId != 2233 || primary.RangeAttributeId != 2236
            || primary.FalloffAttributeId != 2237)
            return Failure(FighterPrimaryError.UnsupportedEffectMetadata);
        // Active is an ordinary-drone launch count, not a fighter ability selection.
        if (source.ActiveDrones != 0) return Failure(FighterPrimaryError.ActiveStateNotSupported);
        if (source.DroneCount <= 0) return Failure(FighterPrimaryError.InvalidMemberCount);
        if (!result.Items.TryGetValue(path, out var values))
            return Failure(FighterPrimaryError.MissingFinalAttribute);
        ReadOnlySpan<(int Id, int Unit)> attributes =
            [(2215, -1), (2226, 104), (2227, 113), (2228, 113), (2229, 113), (2230, 113), (2233, 101)];
        foreach (var (id, unit) in attributes)
        {
            if (!compiled.Data.TryGetAttribute(id, out var definition) || definition.UnitId != unit)
                return Failure(FighterPrimaryError.UnsupportedUnits);
            // No fabricated defaults or raw SDE substitutes for missing final slots.
            if (!compiled.Data.TryGetTypeAttribute(type, id, out _) || !values.TryGetValue(id, out var value))
                return Failure(FighterPrimaryError.MissingFinalAttribute);
            if (!double.IsFinite(value) || value < 0) return Failure(FighterPrimaryError.InvalidFinalAttribute);
        }
        var maximum = values[2215];
        if (maximum is < 1 or > 12 || maximum != Math.Truncate(maximum) || values[2233] <= 0)
            return Failure(FighterPrimaryError.InvalidFinalAttribute);
        if (source.DroneCount > maximum) return Failure(FighterPrimaryError.InvalidMemberCount);
        // Fitting-result issues cannot mask an invalid explicit member selection.
        foreach (var issue in result.Issues)
            if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                return Failure(FighterPrimaryError.UnresolvedFit);
        var multiplier = values[2226];
        var damage = new FitFighterDamage(values[2227] * multiplier, values[2228] * multiplier,
            values[2229] * multiplier, values[2230] * multiplier);
        var perMember = damage.Em + damage.Thermal + damage.Kinetic + damage.Explosive;
        var seconds = values[2233] / 1000;
        var volley = perMember * source.DroneCount;
        var dps = volley / seconds;
        if (!double.IsFinite(perMember) || perMember <= 0 || !double.IsFinite(volley)
            || !double.IsFinite(dps) || dps <= 0)
            return Failure(FighterPrimaryError.InvalidFinalAttribute);
        return new(null, new(path, source.TypeId, EffectId, source.DroneCount, (int)maximum,
            damage, perMember, seconds, volley, dps));
    }

    private static FitFighterPrimaryResult Failure(FighterPrimaryError error) => new(error, null);
}
