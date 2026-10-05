using System.Collections.Generic;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryChargeClassification
{
    internal static EveOrdinaryChargeBarrier? Classify(EveOrdinaryChargePair pair,
        out EveOrdinaryChargeFamily family)
    {
        family = default;
        var group = pair.Module.GroupId;
        if (group == 512 || pair.Charge.GroupId == 88) return EveOrdinaryChargeBarrier.Defender;
        var effects = pair.ModuleDogma?.Effects;
        if (Has(effects, 6422, 6423, 6424)) return EveOrdinaryChargeBarrier.Disruption;
        if (Has(effects, 6427, 2670)) return EveOrdinaryChargeBarrier.Sensor;
        if (Has(effects, 4559, 6135, 6557, 6428)) return EveOrdinaryChargeBarrier.Tracking;
        if (group is 1699 or 1700) return EveOrdinaryChargeBarrier.Flex;
        var barrier = group switch
        {
            4807 => EveOrdinaryChargeBarrier.Breacher,
            862 => EveOrdinaryChargeBarrier.Bomb,
            76 => EveOrdinaryChargeBarrier.CapacitorInjector,
            1156 or 1199 or 1697 or 1698 => EveOrdinaryChargeBarrier.AncillaryRepair,
            899 => EveOrdinaryChargeBarrier.FocusedInterdiction,
            1770 => EveOrdinaryChargeBarrier.CommandBurst,
            481 => EveOrdinaryChargeBarrier.Probe,
            589 => EveOrdinaryChargeBarrier.DeployedProbe,
            483 => EveOrdinaryChargeBarrier.MiningCrystal,
            _ => (EveOrdinaryChargeBarrier?)null,
        };
        if (barrier.HasValue) return barrier;
        if (pair.Charge.GroupId == 4808) return EveOrdinaryChargeBarrier.BreacherCharge;
        var count = 0;
        var selected = 0;
        if (effects is not null)
            foreach (var effect in effects)
                if (effect.IsDefault) { count++; selected = effect.EffectId; }
        if (count != 1 || selected is not (34 or 101)) return EveOrdinaryChargeBarrier.DefaultEffect;
        family = selected == 34 ? EveOrdinaryChargeFamily.ConventionalTurret : EveOrdinaryChargeFamily.Missile;
        return null;
    }

    private static bool Has(IReadOnlyList<EveTypeEffect>? effects, params int[] ids)
    {
        if (effects is not null)
            foreach (var effect in effects)
                foreach (var id in ids)
                    if (effect.EffectId == id) return true;
        return false;
    }
}
