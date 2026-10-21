using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>#673: one loaded skirmish source's static own-fit reception, not fleet or runtime support.</summary>
internal static class SkirmishCommandBurst
{
    internal const string CoverageReason =
        "partial bounded static self-reception #673: published 42530/43556/92458; "
        + "only one activating loaded skirmish source on its own ship hull, with no additional active "
        + "loaded command or phenomena source; online/offline/unloaded sources add no receiver edges; "
        + "charge42838 uses final source2469 for hull552 and2471 for hull70 (DBuff20/60); "
        + "charge42839 uses2469 for fitted module54 requiring skill3435 (DBuff21); "
        + "charge42840 uses2469 for fitted module20 requiring3450 or3454 (DBuff22), once per target; "
        + "offline receivers included; all four receiver channels use PostPercent and native stacking; "
        + "DBuff20/60 use Minimum and21/22 Maximum; winner selection across sources is outside this subset; "
        + "unchanged frozen legacy53ac75391ce1673a2fb591e676a351d10ef51c26 explicit assume_self_reception "
        + "route and independently pinned complete DBuff3542233 definitions adopted at medium confidence "
        + "under auto-decision #673 / 12.1(3); ordinary active rejection is not a successful no-op; "
        + "28 generated legacy controls via tools/capture/skirmish_burst_self.py cover all bearers/charges, "
        + "online/active loaded and offline/active unloaded sources, strength skill11572 at0/III/V, "
        + "Claymore hull, independent signature/agility modifiers and an active propulsion receiver; "
        + "tackle and AB/MWD selectors include measured offline receivers; loaded/offline legacy charge "
        + "participation conflicts with349 parent-online ruling and is not numerically certified; "
        + "SDE3503375 complete census has exactly three published category7/group1770 default6734 bearers, "
        + "no mutation mappings, and exactly three published group1772 charges;6734 has no modifierInfo; "
        + "source6/73/54 and independent6737/6779/5574 charge/skill/hull transformations stay unchanged; "
        + "existing inactive controls and active recipient mismatches/rejections stay unchanged; "
        + "external/multiple-source reception, fleet membership/range eligibility, activation/payment/fuel, "
        + "duration lifecycle and combat admission remain unimplemented; all three weighted references "
        + "remain S2 residual; overall status unimplemented, not whole-effect/S2 completion or "
        + "dual-reference agreement";

    internal static EffectCoverageStatus StaticCoverage(out string reason)
    {
        reason = CoverageReason;
        return EffectCoverageStatus.Unimplemented;
    }

    internal static void SelfReception(StaticData data, EdgeSink sink)
    {
        // Source state is already selected by the generic effect guard; these are support boundaries.
        // Published bearers have no overload effect; generic state admission supplies cold sources.
        if (sink.Source.TypeId is not (42530 or 43556 or 92458) || sink.Source.Other < 0
            || sink.Items[FitItems.Hull].CategoryId != 6) return;
        foreach (var item in sink.Items)
        {
            if (item.Index == sink.Source.Index || item.Kind != ItemKind.Module
                || item.State < ModuleState.Active) continue;
            if ((item.GroupId == 1770 && item.Other >= 0) || item.GroupId == 1815) return;
        }

        // Pinned 3503375 charge identities determine the complete nonempty slot package.
        // The operands are final module slots, retaining generic charge, skill and hull contributions.
        // These module-sourced edges retain normal penalty eligibility; strongest-buff selection
        // is not an exemption from stacking competition with independent receiver modifiers.
        switch (sink.Items[sink.Source.Other].TypeId)
        {
            case 42838: // Evasive Maneuvers: distinct buff IDs20 and60, not one shared operand.
                sink.Add(FitItems.Hull, 552, ModifierOperation.PostPercent, 2469);
                sink.Add(FitItems.Hull, 70, ModifierOperation.PostPercent, 2471);
                break;
            case 42839: // Interdiction Maneuvers: Propulsion Jamming, not a group/name heuristic.
                ModuleReception(sink, 54, 3435);
                break;
            case 42840: // Rapid Deployment: selector union, including offline AB/MWD receivers.
                ModuleReception(sink, 20, 3450, 3454);
                break;
        }
    }

    private static void ModuleReception(EdgeSink sink, int attribute, int firstSkill, int? secondSkill = null)
    {
        // Legacy location_required_skill targets items directly in ship, not their mounted charges.
        // No receiver state guard: offline modules remain eligible, unlike runtime module selectors.
        foreach (var item in sink.Items)
            if (item.Kind == ItemKind.Module
                && (item.Skills.Contains(firstSkill)
                    || secondSkill is { } additional && item.Skills.Contains(additional)))
                sink.Add(item.Index, attribute, ModifierOperation.PostPercent, 2469);
    }
}
