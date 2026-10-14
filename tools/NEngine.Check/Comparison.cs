using System.Globalization;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

/// <summary>One compared value: our result against the agreed reference value.</summary>
internal sealed record Finding(string Cluster, string Detail, ItemAttribute? Target = null);

internal sealed record Outcome(List<Finding> Mismatches, List<Finding> Disputes, int Gaps,
    Dictionary<string, (int Agree, int Total)> Agreement)
{
    internal List<Finding> Adjudications { get; init; } = [];
}

/// <summary>Judges one case against all references. A value both references give and agree on is the standard;
/// unresolved disagreements are disputed; bounded adjudications retain raw evidence and select their authority.
/// A value only one reference gives is judged against it, unless its representation is adjudicated incompatible.
/// Each reference first drops what it does not implement (gaps) and is mapped into SDE dogma representation.</summary>
internal sealed partial class Comparer(StaticData data, Tolerance tolerance, HashSet<int> carriers)
{
    internal StaticData Data => data;
    private const int SkillLevel = 280;

    // Combat projections use the same reference-disagreement and missing-value semantics as fit values.
    public Outcome JudgeStats(IReadOnlyDictionary<string, double> ours, IReadOnlyList<Reference> refs)
    {
        var mismatches = new List<Finding>();
        var disputes = new List<Finding>();
        var agreement = refs.ToDictionary(r => r.Source, _ => (0, 0), StringComparer.Ordinal);
        foreach (var key in refs.SelectMany(r => r.Stats.Keys).Distinct().Order(StringComparer.Ordinal))
        {
            var values = refs.Where(r => r.Stats.ContainsKey(key))
                .ToDictionary(r => r.Source, r => r.Stats[key], StringComparer.Ordinal);
            var parts = key.Split('/');
            var cluster = "combat " + parts[1] + "/" + parts[^1];
            JudgeValue(key, cluster, key, values, ours.TryGetValue(key, out var v) ? v : null,
                "missing statistic", mismatches, disputes, agreement, null);
        }
        foreach (var key in ours.Keys)
            if (!refs.Any(r => r.Stats.ContainsKey(key)))
                mismatches.Add(new("combat reference coverage", "No reference observation for " + key));
        return new(mismatches, disputes, 0, agreement);
    }

    public Outcome Judge(CompiledFit fit, FitResult ours, IReadOnlyList<(string Source, Reference Ref, Quirks Q)> refs)
    {
        var byPath = fit.Items.Where(i => i.Path is not null).ToDictionary(i => i.Path!, StringComparer.Ordinal);
        var expected = new SortedDictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        var labels = new Dictionary<string, (string Cluster, string Path, int Attribute)>(StringComparer.Ordinal);
        var ancillarySources = AncillaryArmorSources(fit).ToDictionary(m => $"{m.Path}|84", StringComparer.Ordinal);
        var minokawaCharges = MinokawaChargeTargets(fit)
            .ToDictionary(c => $"{c.Path}|67", StringComparer.Ordinal);
        foreach (var (key, charge) in minokawaCharges)
        {
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Charge/g{charge.GroupId} {AttributeName(67)}", charge.Path!, 67);
        }
        var ishkurDrones = IshkurShieldTargets(fit).ToDictionary(d => $"{d.Path}|263", StringComparer.Ordinal);
        foreach (var (key, drone) in ishkurDrones)
        {
            // The selected reference is required even if neither capture contains this target.
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Drone/g{drone.GroupId} {AttributeName(263)}", drone.Path!, 263);
        }
        var fittingCpuSources = MediumLauncherCpuSources(fit)
            .ToDictionary(m => $"{m.Path}|50", StringComparer.Ordinal);
        var clawCycles = ClawCycleTargets(fit).ToDictionary(m => $"{m.Path}|51", StringComparer.Ordinal);
        var cloakVelocities = CloakVelocityTargets(fit).ToDictionary(m => $"{m.Path}|306", StringComparer.Ordinal);
        foreach (var (key, module) in cloakVelocities)
        {
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Module/g{module.GroupId} {AttributeName(306)}", module.Path!, 306);
        }
        foreach (var (key, module) in clawCycles)
        {
            // A missing selected authority remains a gap even when both captures omit the target.
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Module/g{module.GroupId} {AttributeName(51)}", module.Path!, 51);
        }
        foreach (var (key, module) in ancillarySources)
        {
            // Seed admitted targets even when both captures lack the applicable Pyfa observation.
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Module/g1698 {AttributeName(84)}", module.Path!, 84);
        }
        foreach (var (key, module) in fittingCpuSources)
        {
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Module/g{module.GroupId} {AttributeName(50)}", module.Path!, 50);
        }
        var capitalRepairPower = CapitalRepairPowerTargets(fit)
            .ToDictionary(m => $"{m.Path}|30", StringComparer.Ordinal);
        foreach (var (key, module) in capitalRepairPower)
        {
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Module/g{module.GroupId} {AttributeName(30)}", module.Path!, 30);
        }
        var conduitSelectors = ConduitSelectorSources(fit)
            .ToDictionary(m => $"{m.Path}|3321", StringComparer.Ordinal);
        foreach (var (key, module) in conduitSelectors)
        {
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Module/g{module.GroupId} {AttributeName(3321)}", module.Path!, 3321);
        }
        var offlineRanges = OfflineTurretRangeTargets(fit)
            .ToDictionary(m => $"{m.Path}|54", StringComparer.Ordinal);
        foreach (var (key, module) in offlineRanges)
        {
            expected[key] = new(StringComparer.Ordinal);
            labels[key] = ($"Module/g{module.GroupId} {AttributeName(54)}", module.Path!, 54);
        }
        var missingCarriers = new Dictionary<string, string>(StringComparer.Ordinal);
        AttributeEvaluationReplay? normalizationReplay = null;
        var gaps = 0;
        var cloakCpuAggregate = ReferenceExclusions.SelectCloakCpuAggregate(fit, data, refs, tolerance);
        foreach (var (source, reference, q) in refs)
        {
            var tainted = Tainted(fit, q);
            var exclusions = ReferenceExclusions.For(source, fit, data);
            if (source == "pyfa" && cloakCpuAggregate) exclusions.Stats.Add("cpu.used");
            foreach (var (path, attributes) in reference.Items)
            {
                if (!byPath.TryGetValue(path, out var item)) continue;
                var kind = item.Kind.ToString();
                foreach (var (attribute, raw) in attributes)
                {
                    if (Skip(item, attribute, reference, q, kind)) continue;
                    var targetAttribute = new ItemAttribute(item.Index, attribute);
                    if (tainted.Contains(targetAttribute) || exclusions.Attributes.Contains(targetAttribute))
                    {
                        // The selected authority's gap is counted by its adjudication, present or absent.
                        var authorityKey = $"{path}|{attribute}";
                        if (!(source == "pyfa" && (ancillarySources.ContainsKey(authorityKey)
                            || minokawaCharges.ContainsKey(authorityKey)
                            || ishkurDrones.ContainsKey(authorityKey) || offlineRanges.ContainsKey(authorityKey)))
                            && !(source == "legacy" && (fittingCpuSources.ContainsKey(authorityKey)
                                || capitalRepairPower.ContainsKey(authorityKey)
                                || cloakVelocities.ContainsKey(authorityKey)
                                || clawCycles.ContainsKey(authorityKey)))) gaps++;
                        continue;
                    }
                    var target = q.Moved.TryGetValue(path, out var m) && m.TryGetValue(attribute, out var to)
                        ? to : path;
                    var (value, missingCarrier) = Unfold(raw, item, attribute, source, q, ours, fit, byPath,
                        ref normalizationReplay);
                    var key = $"{target}|{attribute}";
                    Add(expected, key, source, value);
                    if (missingCarrier is not null) missingCarriers[key] = missingCarrier;
                    labels[key] = ($"{kind}/g{byPath[target].GroupId} {AttributeName(attribute)}", target, attribute);
                }
            }
            foreach (var (stat, value) in reference.Stats)
            {
                if (exclusions.Stats.Contains(stat)) { gaps++; continue; }
                Add(expected, "stat|" + stat, source, value);
                labels["stat|" + stat] = ("stat " + stat, "stat", -1);
            }
        }

        var mismatches = new List<Finding>();
        var disputes = new List<Finding>();
        var adjudications = new List<Finding>();
        var agreement = refs.ToDictionary(r => r.Source, _ => (0, 0), StringComparer.Ordinal);
        foreach (var (key, values) in expected)
        {
            var (cluster, path, attribute) = labels[key];
            ItemAttribute? target = attribute < 0 ? null : new(byPath[path].Index, attribute);
            var toleranceKey = attribute < 0 ? key[5..] : attribute.ToString(CultureInfo.InvariantCulture);
            var (actual, missingKind) = Ours(ours, path, attribute, toleranceKey);
            if (missingCarriers.TryGetValue(key, out var carrier))
            {
                actual = null;
                missingKind = $"missing item {carrier}; charge fold carrier";
            }
            if (ancillarySources.ContainsKey(key))
            {
                JudgeAncillaryArmorSource(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            if (minokawaCharges.ContainsKey(key))
            {
                JudgeMinokawaCharge(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            if (ishkurDrones.ContainsKey(key))
            {
                JudgeIshkurShield(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            if (fittingCpuSources.ContainsKey(key))
            {
                JudgeMediumLauncherCpu(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            if (clawCycles.ContainsKey(key))
            {
                JudgeClawCycle(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            if (cloakVelocities.ContainsKey(key))
            {
                JudgeCloakVelocity(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            if (capitalRepairPower.ContainsKey(key))
            {
                JudgeCapitalRepairPower(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            if (conduitSelectors.ContainsKey(key))
            {
                JudgeConduitSelector(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            if (offlineRanges.ContainsKey(key))
            {
                JudgeOfflineTurretRange(cluster, path, values, actual, missingKind, target,
                    mismatches, adjudications, agreement, ref gaps);
                continue;
            }
            JudgeValue(toleranceKey, cluster, path, values, actual, missingKind, mismatches, disputes, agreement,
                target);
        }
        return new(mismatches, disputes, gaps, agreement) { Adjudications = adjudications };
    }

    /// <summary>Reference disagreement takes precedence over an absent engine item or statistic.
    /// Absence contributes a failed agreement, including when the agreed reference is zero or an SDE default.</summary>
    private void JudgeValue(string key, string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, List<Finding> mismatches, List<Finding> disputes,
        Dictionary<string, (int Agree, int Total)> agreement, ItemAttribute? target)
    {
        var expected = values.Values.First();
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var detail = $"{path} {cluster}: {result} {shown}";
        if (values.Count > 1 && !values.Values.All(v => tolerance.Close(key, expected, v)))
        {
            disputes.Add(new(cluster, detail, target));
            return;
        }

        foreach (var source in values.Keys)
        {
            var (agree, total) = agreement[source];
            var same = actual is { } found && tolerance.Close(key, values[source], found) ? 1 : 0;
            agreement[source] = (agree + same, total + 1);
        }
        if (actual is not { } number || !tolerance.Close(key, expected, number))
            mismatches.Add(new(cluster, detail, target));
    }

    private bool Skip(FitItem item, int attribute, Reference reference, Quirks q, string kind)
        => (q.SkillScaledCarriers && item.Kind == ItemKind.Hull && carriers.Contains(attribute))
           || reference.DataMismatch.Contains((item.TypeId, attribute))
           || (q.NotModeled.TryGetValue(kind, out var not) && not.Contains(attribute))
           || (q.NotModeled.TryGetValue($"{kind}/g{item.GroupId}", out var notGroup) && notGroup.Contains(attribute))
           || (q.OnlyCompare.TryGetValue(kind, out var only) && !only.Contains(attribute))
           || (q.DeclaredOnly.Contains(kind) && !data.TryGetTypeAttribute(data.Type(item.TypeId), attribute, out _));

    /// <summary>Maps a reference value back into SDE representation where the reference folded a factor in.
    /// An absent carrier is a missing output, not an implicit factor. Its settled canonical replay value is used only
    /// to keep reference disagreement/tolerance in the same representation; it never supplies our verdict.</summary>
    private (double Value, string? MissingCarrier) Unfold(double raw, FitItem item, int attribute,
        string source, Quirks q, FitResult ours, CompiledFit fit, Dictionary<string, FitItem> byPath,
        ref AttributeEvaluationReplay? normalizationReplay)
    {
        if (q.Fold is not { } f || item.Kind != ItemKind.Charge || !f.Attributes.Contains(attribute)
            || !item.Skills.Overlaps(f.Skills)) return (raw, null);
        if (UnfoldedOfflineMissile(source, item, fit, f)) return (raw, null);
        double factor;
        string? missingCarrier = null;
        if (ours.Items.TryGetValue(f.FactorPath, out var carrier))
            factor = carrier.GetValueOrDefault(f.FactorAttribute, 1);
        else
        {
            missingCarrier = f.FactorPath;
            normalizationReplay ??= AttributeEvaluationReplay.ReplayInitialEvaluation(fit.Program!);
            var slot = fit.Slots[new(byPath[f.FactorPath].Index, f.FactorAttribute)];
            var settled = normalizationReplay.Slots[slot];
            factor = settled.Value ?? throw new AttributeFaultException(slot, settled.Fault);
        }
        return (factor == 0 ? raw : raw / factor, missingCarrier);
    }

    /// <summary>#296: the frozen legacy 212 binding requires an online loaded launcher with effect101.
    /// Its offline charge capture already uses the canonical damage representation. Pyfa still folds
    /// the factor into that charge. Select the legacy exception from admitted identities and state,
    /// not observed damage, the current carrier value or compiled modifier edges.</summary>
    private bool UnfoldedOfflineMissile(string source, FitItem charge, CompiledFit fit, ChargeDamageFold fold)
    {
        if (source != "legacy" || fold.FactorPath != "char" || fold.FactorAttribute != 212
            || charge.CategoryId != 8 || charge.Other < 0) return false;
        var module = fit.Items[charge.Other];
        if (module.Kind != ItemKind.Module || module.State != ModuleState.Offline
            || module.Other != charge.Index || module.GroupId is 481 or 589 or 4807) return false;
        foreach (var effect in data.TypeEffects(data.Type(module.TypeId)))
            if (effect.EffectId == 101) return true;
        return false;
    }

    /// <summary>Reads a retained comparison target. Judge has already restricted references to admitted
    /// inputs and applied taint, gaps, drift and representation moves; this read does not broaden that boundary.
    /// Only an existing evaluated item can supply an implicit attribute default.</summary>
    private (double? Value, string? MissingKind) Ours(FitResult ours, string path, int attribute, string key)
    {
        if (attribute < 0)
        {
            if (ours.Stats.TryGetValue(key, out var stat)) return (stat, null);
            return (null, "missing statistic");
        }

        // A retained admitted target must exist even if all its reference values equal SDE defaults.
        // Do not turn a missing output item into a fabricated numeric result.
        if (!ours.Items.TryGetValue(path, out var item)) return (null, "missing item");
        if (item.TryGetValue(attribute, out var value)) return (value, null);

        // Sparse attributes on a present item still use the existing SDE default (or zero for an unknown ID).
        var fallback = data.TryGetAttribute(attribute, out var definition) ? definition.DefaultValue : 0;
        return (fallback, null);
    }

    private string AttributeName(int attribute)
        => data.TryGetAttribute(attribute, out var def) ? data.Name(def)
            : attribute.ToString(CultureInfo.InvariantCulture);

    private static void Add(SortedDictionary<string, Dictionary<string, double>> map, string key, string source,
        double v)
    {
        if (!map.TryGetValue(key, out var values)) map[key] = values = new(StringComparer.Ordinal);
        values[source] = v;
    }

    /// <summary>Attributes reached, directly or through other attributes, by an effect the reference does not
    /// implement or implements differently. Effects that only pre-multiply by skillLevel are not gaps: the
    /// reference applies the level where the attribute is used.</summary>
    private HashSet<ItemAttribute> Tainted(CompiledFit fit, Quirks q)
    {
        var tainted = new HashSet<ItemAttribute>();
        var dependents = new Dictionary<ItemAttribute, List<ItemAttribute>>();
        var pending = new Stack<ItemAttribute>();
        foreach (var e in fit.Edges)
        {
            var sources = e.Formula is null ? [e.Source]
                : e.Formula.Where(t => t.Op == FormulaOp.Slot).Select(t => t.Ref);
            foreach (var source in sources)
            {
                if (!dependents.TryGetValue(source, out var list)) dependents[source] = list = [];
                list.Add(e.Target);
            }
            var gap = q.DifferentEffects.Contains(e.EffectId) || (q.Handlers is { } h && !h.Contains(e.EffectId)
                && !SpecialEffects.Handlers.ContainsKey(e.EffectId) && !SkillLevelScaling(e.EffectId));
            if (gap && tainted.Add(e.Target)) pending.Push(e.Target);
        }
        while (pending.Count > 0)
            foreach (var next in dependents.GetValueOrDefault(pending.Pop()) ?? [])
                if (tainted.Add(next)) pending.Push(next);
        return tainted;
    }

    private bool SkillLevelScaling(int effectId)
    {
        var mods = data.Modifiers(data.Effect(effectId));
        if (mods.IsEmpty) return false;
        foreach (var m in mods)
            if (m.Func != ModifierFunc.ItemModifier || m.Operation != 0 || m.ModifyingAttributeId != SkillLevel)
                return false;
        return true;
    }
}
