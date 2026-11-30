using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

/// <summary>One parameter projection for fitted replay and the bounded captured admission families.</summary>
internal static class FittedModuleParameters
{
    internal static CombatModuleInput Source(CombatModuleInput module, CompiledFit fit, FitItem item,
        IReadOnlyDictionary<string, Dictionary<int, double>> values, int effectId, long endUs)
    {
        var attributes = values[item.Path!];
        double A(int attr) => attributes.GetValueOrDefault(attr, fit.Data.Attribute(attr).DefaultValue);
        int Slot(int attr) => fit.Slots[new(item.Index, attr)];
        var armor = effectId is 27 or 6188;
        var source = module with { CycleUs = (long)(A(module.Kind is ModuleKind.Turret or ModuleKind.Missile
            ? 51 : 73) * 1000), Range = A(54), CapacitorCost = A(6) };
        return module.Kind switch
        {
            ModuleKind.Smartbomb => source with { Range = A(99), Damage = A(114),
                Profile = new(1, 0, 0, 0) },
            ModuleKind.StasisWeb => source with { WebPercent = A(20) },
            ModuleKind.TargetPainter => source with { PainterPercent = A(554) },
            ModuleKind.WarpDisruption => source with
                { Warp = new(checked((int)A(105))) { ScramblesMicroJump = effectId == 5934 } },
            ModuleKind.SensorDamp => source with { Damp = new(A(309), A(566), endUs) },
            ModuleKind.TrackingDisruption => source with { Disruption = new(A(767), A(351), A(349)) },
            ModuleKind.Ecm => source with { Ecm = new(A(241), A(239), A(240), A(238), A(2044)) },
            ModuleKind.Neutralizer => source with { Neutralizer = new(A(97), A(2044)) },
            ModuleKind.Nos => source with { Nos = new(A(90), A(2044)) },
            ModuleKind.Injection when item.Other >= 0 => source with
            {
                Injection = new(values[fit.Items[item.Other].Path!][67], fit.Items[item.Other].TypeId),
                Range = 0, CapacitorCost = 0,
            },
            ModuleKind.LocalRepair or ModuleKind.RemoteRepair => source with
            {
                RepairAmount = A(armor ? 84 : 68), RepairAtEnd = armor,
                RepairLayer = armor ? RepairLayer.Armor : RepairLayer.Shield,
                RepairAmountSlot = Slot(armor ? 84 : 68), Falloff = A(2044),
            },
            ModuleKind.RemoteCapacitor => source with
                { RemoteCapacitor = new(Slot(90), Slot(73), Slot(6), Slot(54)) },
            _ => source,
        };
    }

    internal static CombatModuleInput Turret(CombatModuleInput module, CompiledFit fit, FitItem item,
        IReadOnlyDictionary<string, Dictionary<int, double>> values, bool liveSlots)
    {
        var attributes = values[item.Path!];
        double A(int attr) => attributes.GetValueOrDefault(attr, fit.Data.Attribute(attr).DefaultValue);
        int Slot(int attr) => fit.Slots[new(item.Index, attr)];
        return module with { Tracking = A(160), Range = A(54), Falloff = A(158), SignatureResolution = A(620),
            TurretSlots = liveSlots ? new(Slot(160), Slot(54), Slot(158)) : module.TurretSlots };
    }

    internal static CombatModuleInput Weapon(CombatModuleInput module, CompiledFit fit, FitItem item,
        IReadOnlyDictionary<string, Dictionary<int, double>> values, bool liveSlots)
    {
        var charge = values[item.Path + "/charge"];
        double C(int attr) => charge.GetValueOrDefault(attr, fit.Data.Attribute(attr).DefaultValue);
        var profile = new DamageVector(C(114), C(116), C(117), C(118));
        return Turret(module, fit, item, values, liveSlots) with
        {
            Damage = profile.Total * values[item.Path!].GetValueOrDefault(64, fit.Data.Attribute(64).DefaultValue),
            Profile = profile,
            Missile = module.Kind == ModuleKind.Missile
                ? new(C(37), C(281) / 1000, C(4), C(70), C(654), C(653), C(1353), values["ship"][162])
                : module.Missile,
        };
    }

    internal static CombatModuleInput Magazine(CombatModuleInput module, CompiledFit fit, FitItem item,
        IReadOnlyDictionary<string, Dictionary<int, double>> values)
    {
        var attributes = values[item.Path!];
        var charge = values[fit.Items[item.Other].Path!];
        return module with { AmmoPerActivation = 1,
            ReloadCapacity = MagazineCapacity.FromVolumes(attributes[38], charge[161]),
            ReloadDurationUs = (long)(attributes[1795] * 1000) };
    }

    internal static bool Cycle(double ms, out long us)
    {
        var value = ms * 1000;
        us = 0;
        if (!double.IsFinite(value) || value < 1000 || value > 3_600_000_000
            || value != Math.Truncate(value)) return false;
        us = (long)value;
        return true;
    }
}
