using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    private static EffectCoverageStatus ClassifyRemoteWebifierEntity(out string reason)
    {
        // Approved decision6072729682 uses the projected implementation as the medium-confidence reference.
        reason = "SDE 3503375 remoteWebifierEntity has no modifierInfo; 6/73/54 are source inputs and "
            + "2138 identifies recipient resistance; all seven published category18 bearers include four "
            + "group641 defaults and three group100 non-defaults; unchanged Pyfa Effect6690 reads source "
            + "speedFactor/range only in projected context and modifies recipient ship maxVelocity, subject "
            + "to range/offensive-modifier checks and stacking penalties; "
            + "owned-drone dispatch selects passive effects, so deployment does not invoke 6690 on its source; "
            + "legacy reports outside_static_projection for group641 and inactive_state for group100 while "
            + "retaining source parameters; these static API boundaries do not show that drones cannot be "
            + "webified; independent generic source modifiers remain separate; auto-decision #193 / "
            + "6072729682 adopts Pyfa projected behavior at medium confidence; recipient webification and "
            + "combat lifecycle remain unimplemented runtime behavior";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
