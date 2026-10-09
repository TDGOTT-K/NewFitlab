using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #184 / 6072302729: projected recipient behavior is separate from fitted sources.
    private static EffectCoverageStatus SensorDampStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 remoteSensorDampFalloff has no modifierInfo; 6/73/54/2044 bind source "
            + "activation/range and source2138 selects recipient resistance2112, not source writes; "
            + "complete 12-bearer audit retains six published group208 modules, three published "
            + "category23/group440 batteries and three unpublished modules, all default references; "
            + "no official dynamic mapping applies; unchanged Pyfa Effect6422 returns outside projected "
            + "context and only modifies recipient maxTargetRange/scanResolution; frozen legacy "
            + "EveDisruption validates/projects supported final source parameters without source writes; "
            + "nine genuine online/active ship pairs cover every published module, both scripts and "
            + "Maulus/Celestis/Lachesis bonuses, preserving common fitted attributes and statistics; "
            + "independent skill1360/1445/1449/3586/3591, script3597/3598, hull3366/3587/3588/3589/3590/5128/5187 "
            + "and overload5757 effects provide source bonuses through the generic compiler; both unchanged "
            + "reference fitting APIs reject Starbase batteries, so no fitted battery values are certified; "
            + "auto-decision #184 / 6072302729 establishes no-static at medium confidence without a battery "
            + "adapter; recipient sensor reduction, range/falloff, resistance, stacking, payment and "
            + "lifecycle remain separate runtime behavior for C7";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
