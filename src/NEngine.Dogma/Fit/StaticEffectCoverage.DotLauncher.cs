using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #661 / 6223875928, unchanged ARCHITECTURE12.1(5), medium confidence; not a reference capture.
    private static EffectCoverageStatus DotLauncherStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 dotMissileLaunching has no modifierInfo, expressions or attribute bindings; "
            + "complete unfiltered census is two published category8/group4808 default charge bearers85088/85089; "
            + "their descriptions concern boarding damage to target ships, not source or own-hull writes; "
            + "launchers85084/85085 separately carry12/16/default101; no official mutation mappings; "
            + "verified unchanged Pyfa075d5c45 has no Effect12174 and falls back to empty DummyEffect; "
            + "Module.isBreacher/getVolleyParameters/getCycleParametersForDps read final charge parameters "
            + "for derived damage, not fitted attribute transformations; frozen legacy53ac7539 EveFitting "
            + "explicitly excludes group4808/12174 as outside_static_projection or inactive_state before "
            + "attribute processing and excludes launcher group4807 from conventional missile212 binding; "
            + "neither supplies an additional static12174 implementation; auto-decision #661 / 6223875928 "
            + "uses current12.1 step5 at medium confidence for fitted-source no-static only; "
            + "independent generic skills12217/12218/12219/12220/12221 preserve charge5737/5736/37/5735 "
            + "and launcher51, with skill-level scaling12215/12216; raw flight inputs and own-hull values remain; "
            + "tools/capture/dot_launcher_audit.py verifies original pinned sources, not captured final values; "
            + "recipient damage/resistance, projectile flight, activation/payment/cycles/stacking/lifecycle "
            + "and combat support/admission remain outside this slice and are not certified or implemented";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
