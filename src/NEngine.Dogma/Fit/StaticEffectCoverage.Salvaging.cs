using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    private static EffectCoverageStatus SalvagingFamilyStaticCoverage(int effectId, out string reason) =>
        effectId == 5163 ? SalvageDroneStaticCoverage(out reason) : SalvagingStaticCoverage(out reason);

    // #590, unchanged ARCHITECTURE12.1(2); salvaging.py audits sources, dispatch and full bearer census.
    private static EffectCoverageStatus SalvagingStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 salvaging has no modifierInfo or expressions; unpublished, non-offensive, "
            + "non-assistance Target binds source discharge6/duration73/range54, no falloff/resistance; "
            + "complete category7/group1122 census25861/26983/30836/74448 has default2757 and separate12/16; "
            + "published Salvager I25861/II30836 remain in S1, unpublished Civilian26983/QA74448 audit-only; "
            + "all explicitly declare6/73/54/902; no official mutation input/result mappings; unchanged "
            + "Pyfa075d5c45 Effect2757 is active and actually dispatches inherited empty BaseEffect.handler "
            + "in fitted module context; frozen legacy53ac7539 EveFitting/EveStaticUtilityActivation "
            + "validates group1122/skill25863 and SalvageModules signature, recording outside_static_projection "
            + "without source module/hull writes; SalvageModules.Sample reads final73/54/6/902; twelve genuine "
            + "online/active controls cover both published variants, Salvaging III, rig, Noctis and Heron; "
            + "common source attributes and same-source derived outputs are unchanged by activation; "
            + "independent skill4801/4804, rig/implant2794, hull4667/5036/5045/5048/5051 and implant4817 "
            + "modifiers remain generic; auto-decision #590 uses dual agreement12.1(2), high confidence "
            + "for fitted-source no-static only; existing S5 Salvaging #440/#443 reasons and reference policy "
            + "remain intact; assumed-cycle capacitor is not actual payment; salvage acquisition/chance/loot, "
            + "wreck state, range/payment/cycle/lifecycle gameplay remain outside this slice; no combat, "
            + "API/admission expansion, sibling effect changes or whole-S2/runtime completion claim";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
