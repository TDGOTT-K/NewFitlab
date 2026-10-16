using System.Collections.Generic;
using NEngine.Data;
using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

/// <summary>Inventory of effects on published fitting types, including structures and their modules.
/// Runtime means deliberately outside static fitting, not an assertion of combat implementation.</summary>
public static class EffectCoverage
{
    public static bool Includes(in TypeRow type)
    {
        if (!type.Published) return false;
        foreach (var category in StaticEffectCoverage.Scope)
            if (category.CategoryId == type.CategoryId) return category.Included;
        return false;
    }

    public static IReadOnlyList<EffectCoverageEntry> Generate(StaticData data)
    {
        var used = new SortedDictionary<int, SortedSet<int>>();
        foreach (var type in data.Types)
        {
            if (!Includes(type)) continue;
            foreach (var effect in data.TypeEffects(type))
            {
                if (!used.TryGetValue(effect.EffectId, out var types))
                    used.Add(effect.EffectId, types = []);
                types.Add(type.TypeId);
            }
        }
        var entries = new List<EffectCoverageEntry>(used.Count);
        foreach (var (id, types) in used)
        {
            ref readonly var effect = ref data.Effect(id);
            var category = Classify(data, effect, out var reason);
            var status = StaticEffectCoverage.Classify(data, effect, category, reason, out var staticReason);
            entries.Add(new(id, data.Name(effect), category, staticReason, [.. types]) { Status = status });
        }
        return entries;
    }

    public static EffectCoverageCategory Classify(StaticData data, in EffectDef effect, out string reason)
    {
        // A bounded static receiver handler must not grant command-burst combat admission.
        if (effect.EffectId == 6735)
            return Verdict(EffectCoverageCategory.Runtime,
                "partial information self-reception only; emission and runtime receivers remain unsupported",
                out reason);
        if (SpecialEffects.Handlers.ContainsKey(effect.EffectId))
            return Verdict(EffectCoverageCategory.Handler, effect.EffectId == 4928
                ? "initial static armor resistances only; runtime adaptation is not implemented"
                : effect.EffectId == 6753 ? TitanPhenomena.CoverageReason
                : effect.EffectId == EntosisLink.EffectId ? EntosisLink.CoverageReason
                : effect.EffectId == InterdictionField.EffectId ? InterdictionField.CoverageReason
                : effect.EffectId == 17
                    ? "fitted mining yield consumes drone 428 / 100 and eligible character 428 / 100; "
                        + "skill 6663 writes drone 428 instead of 77; independent 5030 reaches ore drones once; "
                        + "auto-decision #176 adopts Pyfa source yield; extraction/delivery remain runtime"
                : "registered SpecialEffects handler", out reason);
        if (SpecialEffects.Ignored.Contains(effect.EffectId))
            return Verdict(EffectCoverageCategory.Marker,
                "skill points conversion is replaced by the explicit skill profile", out reason);

        var modifiers = data.Modifiers(effect);
        var runtime = false;
        foreach (var modifier in modifiers)
        {
            var support = ModifierSupport.Classify(modifier, out var detail);
            if (support == EffectCoverageCategory.Gap)
                return Verdict(support, detail, out reason);
            runtime |= support == EffectCoverageCategory.Runtime;
            if (support == EffectCoverageCategory.Generic
                && (!data.TryGetAttribute(modifier.ModifiedAttributeId, out _)
                    || !data.TryGetAttribute(modifier.ModifyingAttributeId, out _)))
                return Verdict(EffectCoverageCategory.Gap, "modifier references an unknown attribute", out reason);
        }
        if (effect.Category is EffectCategory.Target or EffectCategory.Area or EffectCategory.Dungeon)
            return Verdict(EffectCoverageCategory.Runtime,
                $"{effect.Category} category is excluded from static fitting", out reason);
        if (effect.Category is not (EffectCategory.Passive or EffectCategory.Active or EffectCategory.Online
            or EffectCategory.Overload or EffectCategory.System))
            return Verdict(EffectCoverageCategory.Gap, $"unknown effect category {(int)effect.Category}", out reason);
        if (runtime)
            return Verdict(EffectCoverageCategory.Gap,
                "static effect contains target modifiers or EffectStopper requiring runtime support", out reason);
        if (!modifiers.IsEmpty)
            return Verdict(EffectCoverageCategory.Generic,
                "all modifiers supported by the generic compiler", out reason);
        if (MarkerReason(effect.EffectId) is { } marker)
            return Verdict(EffectCoverageCategory.Marker, marker, out reason);
        if (RuntimeReason(effect.EffectId) is { } behavior)
            return Verdict(EffectCoverageCategory.Runtime, behavior, out reason);
        return Verdict(EffectCoverageCategory.Gap, "no modifierInfo, registered handler or deliberate exclusion",
            out reason);
    }

    private static string? MarkerReason(int effectId) => effectId switch
    {
        11 or 12 or 13 or 2663 or 3772 or 6306 => "slot marker; fitting placement does not add attribute edges",
        40 or 42 => "launcher/turret hardpoint marker; no attribute transformation",
        _ => null,
    };

    private static string? RuntimeReason(int effectId) => effectId switch
    {
        4 or 26 or 27 or 4936 or 5275 => "repair cycles consume capacitor or charges and change current hitpoints",
        48 => "capacitor booster consumes charges and changes current capacitor",
        38 or 101 or 103 or 104 or 127 or 2971 or 6443 or 6472 or 6473 or 6474 or 6485 or 11691
            => "weapon firing/damage delivery is a runtime action",
        55 => "automatic targeting acquires combat targets at runtime",
        // #152: structure online lifecycle is distinct from static attribute transformations.
        901 => "structure online state, CPU/PG load, fuel and reinforcement require runtime structure logic",
        1022 or 1023 => "Starbase anchoring/unanchoring requires runtime spatial and structure lifecycle state",
        3793 => "probe launching is a runtime action",
        4921 or 6208 or 12126 => "micro jump movement is a runtime action",
        // SDE 3503375 Reaper descriptions/2428/2427 specify timed restrictions after firing.
        // #24 excludes Pyfa Effect6201's active speed/warp snapshot from static fitting.
        6201 => "Reaper firing, swept spatial targeting, damage and capacitor wave are not implemented; "
            + "post-firing 30 s immobility and 300 s dock/tether/cloak/jump restrictions are runtime "
            + "and are not implemented; static fitting does not apply self speed/warp changes",
        6439 or 6440 or 6441 or 6442 => "fighter movement abilities require an independent runtime entity",
        6476 => "area web changes recipient velocity, not fitted source or own-hull attributes; "
            + "source speed20 and duration2280 remain independent; recipient/runtime behavior is unimplemented",
        6477 => "area neut drains recipient capacitor, not fitted source or own-hull attributes; "
            + "source amount97 remains independent; recipient/runtime behavior is unimplemented",
        6478 or 6479 or 6481 or 6482 or 6513 or 6714
            => "area electronic warfare is applied to combat targets at runtime",
        // SDE 3503375 type 42522 describes PANIC bonuses on the source hull and fleet recipients.
        // No modifierInfo or reference adapter establishes a separate local transformation.
        // Module duration attributes are already modified by generic skill effect 6807.
        6719 => "PANIC invulnerability and shield/motion bonuses apply to runtime recipients, including source hull; "
            + "recipient application and activation gameplay are not implemented; "
            + "module duration bonuses are calculated by generic skill modifiers",
        // Pyfa Effect6732 emits already-calculated source values; legacy requires runtime receivers.
        // Loaded-charge/skill/hull source bonuses are generic effects 6737/6776/5572, not this effect.
        6732 => "armor command burst applies bonuses to recipients; receiver application is not implemented; "
            + "module-local source values are calculated by charge, skill and hull modifiers",
        6733 => "shield burst receiver application is unimplemented; "
            + "source charge/skill/hull modifiers are generic (6737/6777/5573)",
        6734 => "skirmish burst receiver application is unimplemented; "
            + "source charge/skill/hull modifiers are generic (6737/6779/5574)",
        6736 => "mining burst receiver application is unimplemented; "
            + "source charge/skill/hull modifiers are generic (6737/6780/3744)",
        7120 => "cyno jammer service changes system behavior at runtime",
        8093 or 8364 => "clone/compression service requires a runtime service job",
        _ => null,
    };

    private static EffectCoverageCategory Verdict(EffectCoverageCategory category, string message, out string reason)
    {
        reason = message;
        return category;
    }
}
