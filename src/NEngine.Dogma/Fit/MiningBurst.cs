using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>#674: one cold loaded mining source's assumed static reception, not emission or fleet support.</summary>
// Reference: frozen53ac7539 EveStaticCommandBurstContext / CommandBursts.Targets / Overlay.
// Complete DBuff3542233 is independently pinned, not inferred from sibling command families or SDE names.
internal static class MiningBurst
{
    internal const int EffectId = 6736;
    internal const string CoverageReason =
        "partial: single-source static self-reception for cold loaded mining sources 42528/43551/92456; "
        + "all four charges 42829/42830/42831/90733 retain complete packages, including hull5979 "
        + "PostAssignment from final2471 with native bounds; DBuff23/24 select module54 or6/73 by direct "
        + "skills3386/16281/25544; DBuff25 selects mounted group482/663 crystal783 through skill3386 "
        + "group483 hosts; DBuff2516 selects module5967 by3386/16281 and2517 selects3154 by all three skills; "
        + "offline receivers are included, selector unions apply once, native stacking and provenance retained; "
        + "unchanged frozen legacy explicit assume_self_reception and complete DBuff3542233 adopted at "
        + "medium confidence under auto-decision #674 / 6221927680 / 12.1(3); "
        + "36 genuine generated legacy controls via tools/capture/mining_burst_self.py cover all bearers/charges, "
        + "online/active pairs, unloaded active/offline sources, Mining Director0/III/V, Orca hull, mindlink "
        + "and active industrial core with final source operands and native hull5979 bounds; ore/gas offline "
        + "receivers and both mounted crystal groups are measured; ice selector is definition/regression-only "
        + "because ice harvesters and these sources have no common explicitly admitted hull; "
        + "loaded/offline legacy charge participation conflicts with349 and is not numerically certified; "
        + "rejected prerequisite/hardpoint controls are retained as failures, not passing references; "
        + "source charge/skill/hull modifiers remain generic (6737/6780/3744 and independent paths); "
        + "inactive #20 references and ordinary active recipient mismatches/rejections remain unchanged; "
        + "overheated sources, additional active loaded command sources or active phenomena, external "
        + "reception, fleet/range eligibility, payment/fuel/duration lifecycle remain unsupported; "
        + "all three weighted S2 references remain unimplemented, not whole-effect or S2 completion";

    internal static EffectCoverageStatus StaticCoverage(out string reason)
    {
        reason = CoverageReason;
        return EffectCoverageStatus.Unimplemented;
    }

    internal static void SelfReception(StaticData data, EdgeSink sink)
    {
        // Activation selection belongs to Targets.EffectLive. The remaining checks bound this subset.
        if (sink.Items[FitItems.Hull].CategoryId != 6 || sink.Source.Other < 0
            || sink.Source.State == ModuleState.Overload
            || sink.Source.TypeId is not (42528 or 43551 or 92456)) return;
        foreach (var item in sink.Items)
            if (item.Kind == ItemKind.Module && item.Index != sink.Source.Index
                && item.State >= ModuleState.Active
                && (item.GroupId == 1815 || item.GroupId == 1770 && item.Other >= 0)) return;
        var charge = sink.Items[sink.Source.Other].TypeId;
        if (charge is not (42829 or 42830 or 42831 or 90733)) return;

        // DBuff2474 is part of EVERY package. Do not replace its sampled assignment with a boolean.
        sink.Add(FitItems.Hull, 5979, ModifierOperation.PostAssign, 2471);
        foreach (var item in sink.Items)
        {
            // Original location_required_skill selects ship-mounted modules, not their child charges.
            // It does not require receivers online. A union selects each item/attribute only once.
            if (item.Kind != ItemKind.Module) continue;
            var ore = item.Skills.Contains(3386);
            var ice = item.Skills.Contains(16281);
            var gas = item.Skills.Contains(25544);
            if (charge == 42831)
            {
                CrystalPreservation(sink, item, ore);
                continue;
            }
            if (!ore && !ice && !gas) continue;
            if (charge == 42829) Percent(sink, item.Index, 54, 2469);
            else if (charge == 42830)
            {
                Percent(sink, item.Index, 6, 2469);
                Percent(sink, item.Index, 73, 2469);
            }
            else
            {
                if (ore || ice) Percent(sink, item.Index, 5967, 2469);
                Percent(sink, item.Index, 3154, 2473);
            }
        }
    }

    private static void CrystalPreservation(EdgeSink sink, FitItem host, bool requiresMining)
    {
        // Frozen CommandBursts.Targets(DBuff25) uses EveSemanticTargets.MountedPayloads, not module783.
        if (!requiresMining || host.GroupId != 483 || host.Other < 0) return;
        var crystal = sink.Items[host.Other];
        if (crystal.Kind == ItemKind.Charge && crystal.GroupId is 482 or 663)
            Percent(sink, crystal.Index, 783, 2469);
    }

    private static void Percent(EdgeSink sink, int target, int attribute, int operand)
        // Keep ordinary module-origin stacking; the target's SDE stackable flag decides eligibility.
        => sink.Add(target, attribute, ModifierOperation.PostPercent, operand);
}
