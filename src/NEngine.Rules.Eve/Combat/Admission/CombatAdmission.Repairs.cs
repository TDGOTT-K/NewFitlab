using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError RemoteRepairs(CombatScenario input, CombatShipInput[] ships)
    {
        var present = false;
        foreach (var ship in ships)
            foreach (var module in ship.Modules) present |= module.Kind == ModuleKind.RemoteRepair;
        if (!present)
        {
            foreach (var ship in ships)
                if (ship.RepairFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        if (ships.Length is < 2 or > 5 || input.Commands is not null || input.DampStopAtUs is not null)
            return CombatAdmissionError.Value;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.RepairFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Velocity != Vec3.Zero
                || ship.Drone is not null || ship.DroneFit is not null || ship.NeutralizerFit is not null
                || ship.NosFit is not null || ship.InjectionFit is not null || ship.EcmFit is not null
                || ship.DampFit is not null || ship.DisruptionFit is not null || ship.WarpFit is not null
                || ship.WebFit is not null || ship.PainterFit is not null || ship.Modules.Count > 2)
                return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                    return CombatAdmissionError.Value;
            foreach (var fitted in fit.Items)
                if (fitted.Kind == ItemKind.Module && fitted.State != ModuleState.Online)
                    return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            if (hull[854] != 0 || hull[2116] != 1) return CombatAdmissionError.Value;
            var modules = new CombatModuleInput[ship.Modules.Count];
            var bindings = new HashSet<int>();
            for (var m = 0; m < modules.Length; m++)
            {
                var module = ship.Modules[m];
                if (module.Kind != ModuleKind.RemoteRepair) return CombatAdmissionError.Value;
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) item = candidate;
                if (item is not { Kind: ItemKind.Module, GroupId: 325 or 41, Other: -1 }
                    || !bindings.Add(item.Index)) return CombatAdmissionError.Value;
                var armor = item.GroupId == 325;
                if (!item.Skills.Contains(armor ? 16069 : 3422)) return CombatAdmissionError.Value;
                var recognized = false;
                foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    recognized |= effect.IsDefault && effect.EffectId == (armor ? 6188 : 6186);
                var a = result.Items[module.FitPath!];
                var cycle = a[73] * 1000;
                if (!recognized || !double.IsFinite(cycle) || cycle < 1000 || cycle > 3_600_000_000
                    || cycle != Math.Truncate(cycle) || !NonNegative(a[2044])
                    || a.GetValueOrDefault(2796) != 0 || a.GetValueOrDefault(2797) != 0)
                    return CombatAdmissionError.Value;
                CombatShipInput? recipient = null;
                foreach (var target in ships)
                    if (target.Id == module.Target) recipient = target;
                if (recipient is null || recipient.Id == ship.Id || recipient.Team != ship.Team)
                    return CombatAdmissionError.Target;
                var distance = (ship.Position - recipient.Position).Length();
                // This experiment captures full-strength delivery and out-of-range retry, not falloff math.
                if (distance > a[54] && distance <= a[54] + 3 * a[2044])
                    return CombatAdmissionError.Value;
                modules[m] = module with
                {
                    CycleUs = (long)cycle, Range = a[54], Falloff = a[2044], CapacitorCost = a[6],
                    RepairAmount = a[armor ? 84 : 68], RepairAtEnd = armor,
                    RepairLayer = armor ? RepairLayer.Armor : RepairLayer.Shield,
                    RepairAmountSlot = fit.Slots[new(item.Index, armor ? 84 : 68)],
                };
            }
            CombatLayerInput Layer(CombatLayerInput initial, int capacity, int em, int explosive,
                int kinetic, int thermal) => new(hull[capacity], initial.Hitpoints,
                    new(hull[em], hull[explosive], hull[kinetic], hull[thermal]));
            ships[s] = ship with
            {
                Modules = modules, LockRange = hull[76], SignatureRadius = hull[552],
                CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
                ShieldRechargeSeconds = hull[479] / 1000,
                Shield = Layer(ship.Shield, 263, 271, 272, 273, 274),
                Armor = Layer(ship.Armor, 265, 267, 268, 269, 270),
                Hull = Layer(ship.Hull, 9, 113, 111, 109, 110),
            };
        }
        return CombatAdmissionError.None;
    }
}
