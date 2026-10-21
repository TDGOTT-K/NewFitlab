using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>6733's single-source static self reception, not external reception or emission lifecycle.</summary>
internal static class ShieldCommandBurst
{
    internal const int EffectId = 6733;

    internal const string CoverageReason =
        "partial: single-source static self-reception for published Shield I/II/Vigilant 42529/43555/88261; "
        + "one active loaded source on its own ship hull, with no additional active loaded command or "
        + "phenomena sources; offline/online and unloaded sources add no receiver edges; "
        + "complete SDE3503375 census retains exactly three default category7/group1770 bearers, "
        + "independent12/16/5264, no mutation mappings; active6733 has no modifierInfo or expressions, "
        + "6/73/54 bind source inputs; published1769 charges42694/42695/42696 declare slot1 IDs11/10/12, "
        + "other slots zero; existing generic6737/6777/5573 supply charge/skill/hull source values; "
        + "T2/Vigilant raw strength1.25 and Vigilant range18000/buffDuration80000 remain unchanged; "
        + "frozen legacy53ac75391ce1673a2fb591e676a351d10ef51c26 explicit assume_self_reception "
        + "adopted at medium confidence under auto-decision #672 / 12.1(3), not its ordinary active rejection; "
        + "independently versioned DBuff3542233 definitions10/11/12 use PostPercent and native stacking: "
        + "Harmonizing hull271/272/273/274, Active Shielding module6/73 requiring3416/3422/24571 "
        + "including offline modules with selector-union deduplication, Extension hull263; "
        + "capital local21802 is not selected; consume final source2469 with source/effect explanations; "
        + "companion3542233 is not SDE3503375 certification; 28 genuine unchanged-native controls cover "
        + "all nine bearer/charge pairs online/active, Drake, skill0/3, capital remote/local selectors and "
        + "unloaded/offline-unloaded states with full unfiltered receiver attributes; "
        + "preserve #20 inactive controls and active recipient diagnostics without filters; "
        + "active combat replay explicitly rejects6733 despite this static handler; "
        + "external/multiple-source reception, fleet/range eligibility, activation/payment/fuel/duration "
        + "lifecycle remain unimplemented; overall unimplemented, all three weighted references remain "
        + "S2 residual, no whole-S2/runtime completion or public API/combat/admission expansion";

    internal static EffectCoverageStatus StaticCoverage(out string reason)
    {
        reason = CoverageReason;
        return EffectCoverageStatus.Unimplemented;
    }

    internal static void SelfReception(StaticData data, EdgeSink sink)
    {
        // Targets.EffectLive supplies activation; FitItems supplies only admitted modules and charges.
        // This boundary is deliberately narrower than the reference's explicit external-source context.
        if (sink.Source.TypeId is not (42529 or 43555 or 88261) || sink.Source.Other < 0
            || sink.Items[FitItems.Hull].CategoryId != 6) return;
        foreach (var item in sink.Items)
            if (item.Index != sink.Source.Index && item.Kind == ItemKind.Module && item.State >= ModuleState.Active
                && (item.GroupId == 1770 && item.Other >= 0 || item.GroupId == 1815)) return;

        // The locked charge package has only slot1 populated. 6737 already assigns its ID and scales
        // the source value; never repeat that transformation or freeze a skill/hull-adjusted strength.
        var buff = sink.Items[sink.Source.Other].TypeId switch
        {
            42695 => 10,
            42694 => 11,
            42696 => 12,
            _ => 0,
        };
        if (buff == 10)
            for (var attribute = 271; attribute <= 274; attribute++) Add(FitItems.Hull, attribute);
        else if (buff == 12) Add(FitItems.Hull, 263);
        else if (buff == 11)
        {
            // Legacy location_required_skill selects modules even when offline. Loaded charges are
            // located on their parent module, not the hull. A union avoids duplicate selector hits.
            foreach (var item in sink.Items)
                if (item.Kind == ItemKind.Module && (item.Skills.Contains(3416)
                    || item.Skills.Contains(3422) || item.Skills.Contains(24571)))
                {
                    Add(item.Index, 6);
                    Add(item.Index, 73);
                }
        }

        // Native stackable flags decide penalties; resistance competes with ordinary percent edges.
        void Add(int target, int attribute)
            => sink.Add(target, attribute, ModifierOperation.PostPercent, 2469, penalized: true);
    }
}
