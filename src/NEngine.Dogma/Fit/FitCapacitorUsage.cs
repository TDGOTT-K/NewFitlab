using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public enum CapacitorUsageStatus : byte { Inactive, ReceiptExcluded, Available, Unavailable }
public enum CapacitorUsageUnavailable : byte
{
    AmbiguousOrMissingDefaultEffect, UnsupportedActivationEffect, MultipleDischargeEffects,
    ActivationRequiresSelectedCharge, MissingActivationAttributeMetadata, MissingFinalActivationAttribute,
    UnsupportedReactivationDelay, UnsupportedActivationUnits, InvalidFinalActivationValue
}

public sealed record FitCapacitorSource(int EffectId, int? DischargeAttributeId, int? DurationAttributeId);
public sealed record FitCapacitorModule(string Path, int TypeId, ModuleState State, CapacitorUsageStatus Status,
    FitCapacitorSource? Source, double? CostGjPerActivation, double? CycleSeconds,
    double? OwnUsageGjPerSecond, CapacitorUsageUnavailable? UnavailableReason);
public sealed record FitCapacitorResult(bool Complete, double? TotalOwnUsageGjPerSecond,
    double KnownOwnUsageSubtotalGjPerSecond, IReadOnlyList<FitCapacitorModule> Modules);

/// <summary>Opt-in initial-cycle own payment, not net recharge, stability or a runtime simulation.</summary>
public static class FitCapacitorUsage
{
    /// <summary>Reads the admitted compilation and its final attributes; does not compile or evaluate again.</summary>
    public static FitCapacitorResult Compute(CompiledFit compiled, FitResult result)
    {
        var rows = new List<FitCapacitorModule>();
        var complete = true;
        foreach (var issue in result.Issues)
            if (issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT") complete = false;
        double subtotal = 0;
        foreach (var item in compiled.Items)
        {
            if (item.Kind != ItemKind.Module) continue;
            var row = Module(compiled.Data, item, result);
            rows.Add(row);
            if (row.UnavailableReason is not null) complete = false;
            else subtotal += row.OwnUsageGjPerSecond!.Value;
        }
        return new(complete, complete ? subtotal : null, subtotal, rows);
    }

    private static FitCapacitorModule Module(StaticData data, FitItem item, FitResult result)
    {
        // The reference counts one default activation, not passive, online or overload modifier effects.
        var defaults = new List<EffectDef>();
        var discharges = new List<int>();
        foreach (var entry in data.TypeEffects(data.Type(item.TypeId)))
        {
            ref readonly var effect = ref data.Effect(entry.EffectId);
            if (entry.IsDefault) defaults.Add(effect);
            if (effect.EffectId != 16 && (effect.Category is EffectCategory.Active
                or EffectCategory.Target or EffectCategory.Area) && effect.DischargeAttributeId >= 0)
                discharges.Add(effect.EffectId);
        }
        var selected = defaults.Count == 1 ? defaults[0] : (EffectDef?)null;
        var source = selected is { } e ? new FitCapacitorSource(e.EffectId,
            e.DischargeAttributeId < 0 ? null : e.DischargeAttributeId,
            e.DurationAttributeId < 0 ? null : e.DurationAttributeId) : null;
        FitCapacitorModule Row(CapacitorUsageStatus status, double? cost, double? cycle, double? rate,
            CapacitorUsageUnavailable? reason = null)
            => new(item.Path!, item.TypeId, item.State, status, source, cost, cycle, rate, reason);
        FitCapacitorModule Unavailable(CapacitorUsageUnavailable reason)
            => Row(CapacitorUsageStatus.Unavailable, null, null, null, reason);
        if (item.State < ModuleState.Active) return Row(CapacitorUsageStatus.Inactive, null, null, 0);
        if (selected is not { } activation)
            return Unavailable(CapacitorUsageUnavailable.AmbiguousOrMissingDefaultEffect);
        // Neither the charge's injected amount nor any NOS/remote receipt is a negative own payment.
        if (activation.EffectId == 48) return Row(CapacitorUsageStatus.ReceiptExcluded, null, null, 0);
        if (!Supported(activation.EffectId)) return Unavailable(CapacitorUsageUnavailable.UnsupportedActivationEffect);
        foreach (var effectId in discharges)
        {
            ref readonly var effect = ref data.Effect(effectId);
            // Identical bindings are not separate payments; the reference selects the default once.
            if (effect.DischargeAttributeId != activation.DischargeAttributeId
                || effect.DurationAttributeId != activation.DurationAttributeId)
                return Unavailable(CapacitorUsageUnavailable.MultipleDischargeEffects);
        }
        if (activation.EffectId is 9 or 10 or 34 && item.Other < 0)
            return Unavailable(CapacitorUsageUnavailable.ActivationRequiresSelectedCharge);
        if (activation.DischargeAttributeId < 0 || activation.DurationAttributeId < 0)
            return Unavailable(CapacitorUsageUnavailable.MissingActivationAttributeMetadata);
        var values = result.Items[item.Path!];
        // No fallback: actual final slots retain skills, hull, charge, state and mutation effects.
        if (!values.TryGetValue(activation.DischargeAttributeId, out var cost)
            || !values.TryGetValue(activation.DurationAttributeId, out var duration))
            return Unavailable(CapacitorUsageUnavailable.MissingFinalActivationAttribute);
        if (values.TryGetValue(669, out var delay) && delay != 0)
            return Unavailable(CapacitorUsageUnavailable.UnsupportedReactivationDelay);
        if (!data.TryGetAttribute(activation.DischargeAttributeId, out var costDef)
            || costDef.UnitId != 114 || !data.TryGetAttribute(activation.DurationAttributeId, out var timeDef)
            || timeDef.UnitId != 101) return Unavailable(CapacitorUsageUnavailable.UnsupportedActivationUnits);
        var seconds = duration / 1000;
        var rate = cost / seconds;
        if (!double.IsFinite(cost) || cost < 0 || !double.IsFinite(seconds) || seconds <= 0
            || !double.IsFinite(rate)) return Unavailable(CapacitorUsageUnavailable.InvalidFinalActivationValue);
        return Row(CapacitorUsageStatus.Available, cost, seconds, rate);
    }

    // Ordinary source-backed initial-cycle families; no special timing or charge-conditional expansion.
    private static bool Supported(int effect)
        => effect is 4 or 9 or 10 or 27 or 34 or 6184 or 6197 or 6731;
}
