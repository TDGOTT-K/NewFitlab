using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioModules
{
    internal static List<CombatModuleInput> Build(ScenarioInput input, ScenarioShip ship, CompiledFit fit)
    {
        var values = fit.Evaluate().Items;
        var modules = new List<CombatModuleInput>();
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module || item.State == ModuleState.Offline) continue;
            var effectId = 0;
            ModuleKind? kind = null;
            foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                if (effect.IsDefault && ReplayMechanisms.Kind(effect.EffectId) is { } k)
                { effectId = effect.EffectId; kind = k; }
            if (kind is null) continue;
            var path = item.Path!;
            double A(int attr) => values[path].TryGetValue(attr, out var v) ? v : fit.Data.Attribute(attr).DefaultValue;
            var active = item.State >= ModuleState.Active;
            var variant = ReplayMechanisms.Variant(fit, item, kind.Value, values[path]);
            if (variant)
            {
                if (active) throw Unsupported(ship.Id, item, effectId, "variant outside C1-C8 runtime coverage");
                // Online-only unsupported actions remain inert; activation will be rejected by World.
                continue;
            }
            int Slot(int attr) => fit.Slots[new(item.Index, attr)];
            var friendly = kind is ModuleKind.RemoteRepair or ModuleKind.RemoteCapacitor;
            var target = input.Commands?.OrderBy(c => c.Tick).FirstOrDefault(c => c.Command.Ship == ship.Id
                && c.Command.Action == "activate" && c.Command.Module == path
                && input.Ships.Any(s => s.Id == c.Command.Target && s.Id != ship.Id))?.Command.Target
                ?? input.Ships.FirstOrDefault(s => s.Id != ship.Id && (s.Team == ship.Team) == friendly)?.Id;
            if (kind is ModuleKind.LocalRepair or ModuleKind.Injection) target = null;
            if (target is null && kind is not (ModuleKind.LocalRepair or ModuleKind.Injection))
            {
                if (!active) continue;
                throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + path + "/target");
            }
            var cycle = Us(A(kind is ModuleKind.Turret or ModuleKind.Missile ? 51 : 73), ship.Id + "/" + path);
            var baseModule = new CombatModuleInput(path, kind.Value, active, target, 0, cycle, A(54), A(6), default,
                FitPath: path);
            var armor = effectId is 27 or 6188;
            var end = input.DurationSeconds * CombatRuleSet.TickUs;
            var module = kind switch
            {
                ModuleKind.StasisWeb => baseModule with { WebPercent = A(20), StopAtUs = end },
                ModuleKind.TargetPainter => baseModule with { PainterPercent = A(554), StopAtUs = end },
                ModuleKind.WarpDisruption => baseModule with { Warp = new(checked((int)A(105))) },
                ModuleKind.SensorDamp => baseModule with { Damp = new(A(309), A(566), end) },
                ModuleKind.TrackingDisruption => baseModule with { Disruption = new(A(767), A(351), A(349)) },
                ModuleKind.Ecm => baseModule with { Ecm = new(A(241), A(239), A(240), A(238), A(2044)) },
                ModuleKind.Neutralizer => baseModule with { Neutralizer = new(A(97), A(2044)) },
                ModuleKind.Nos => baseModule with { Nos = new(A(90), A(2044)) },
                ModuleKind.LocalRepair or ModuleKind.RemoteRepair => baseModule with
                {
                    RepairAmount = A(armor ? 84 : 68), RepairAtEnd = armor,
                    RepairLayer = armor ? RepairLayer.Armor : RepairLayer.Shield,
                    RepairAmountSlot = Slot(armor ? 84 : 68), Falloff = A(2044),
                },
                ModuleKind.RemoteCapacitor => baseModule with
                    { RemoteCapacitor = new(Slot(90), Slot(73), Slot(6), Slot(54)) },
                ModuleKind.Turret or ModuleKind.Missile => Weapon(baseModule, item, ship, fit, values),
                ModuleKind.Injection => Injector(baseModule, item, ship, fit, values),
                _ => throw new ScenarioFault("UNSUPPORTED_MECHANISM", ship.Id + "/" + path),
            };
            modules.Add(module);
        }
        return modules;
    }

    private static CombatModuleInput Weapon(CombatModuleInput module, FitItem item, ScenarioShip ship,
        CompiledFit fit, IReadOnlyDictionary<string, Dictionary<int, double>> values)
    {
        var path = item.Path!;
        if (item.Other < 0) throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + path + "/charge");
        var charge = values[path + "/charge"];
        double C(int a) => charge.TryGetValue(a, out var v) ? v : fit.Data.Attribute(a).DefaultValue;
        double A(int a) => values[path].TryGetValue(a, out var v) ? v : fit.Data.Attribute(a).DefaultValue;
        var profile = new DamageVector(C(114), C(116), C(117), C(118));
        var capacity = checked((int)(A(38) / C(161)));
        var supply = ship.Supplies?.GetValueOrDefault(path) ?? new(capacity, 0);
        if (supply.Loaded < 0 || supply.Reserve < 0 || supply.Loaded > capacity)
            throw new ScenarioFault("INVALID_INPUT", ship.Id + "/supplies/" + path);
        int Slot(int a) => fit.Slots[new(item.Index, a)];
        return module with
        {
            Damage = profile.Total * A(64), Profile = profile, Tracking = A(160), SignatureResolution = A(620),
            Falloff = A(158), Ammo = supply.Loaded, AmmoPerActivation = 1, ReloadCapacity = capacity,
            ReloadDurationUs = Us(A(1795), path), ReloadReserve = supply.Reserve, AutomaticReload = supply.Reserve > 0,
            ReloadChargeTypeId = fit.Items[item.Other].TypeId,
            TurretSlots = module.Kind == ModuleKind.Turret ? new(Slot(160), Slot(54), Slot(158)) : null,
            Missile = module.Kind == ModuleKind.Missile
                ? new(C(37), C(281) / 1000, C(4), C(70), C(654), C(653), C(1353), values["ship"][162]) : null,
        };
    }

    private static CombatModuleInput Injector(CombatModuleInput module, FitItem item, ScenarioShip ship,
        CompiledFit fit, IReadOnlyDictionary<string, Dictionary<int, double>> values)
    {
        if (item.Other < 0) throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + item.Path + "/charge");
        var charge = fit.Items[item.Other];
        var a = values[item.Path!];
        var c = values[item.Path! + "/charge"];
        var capacity = checked((int)(a[38] / c[161]));
        var supply = ship.Supplies?.GetValueOrDefault(item.Path!) ?? new(capacity, 0);
        if (supply.Loaded < 0 || supply.Reserve < 0 || supply.Loaded > capacity)
            throw new ScenarioFault("INVALID_INPUT", ship.Id + "/supplies/" + item.Path);
        if (supply.Reserve > 0)
            throw Unsupported(ship.Id, item, 48, "injector reserve/reload outside C1-C8 runtime coverage");
        return module with { Injection = new(c[67], charge.TypeId), Ammo = supply.Loaded, AmmoPerActivation = 1,
            ReloadCapacity = capacity, ReloadDurationUs = Us(a[1795], item.Path!), CapacitorCost = 0, Range = 0 };
    }

    internal static List<MechanismDiagnostic> ValidateReceivers(List<CombatShipInput> ships,
        Dictionary<string, CompiledFit> fits)
    {
        var failures = new List<MechanismDiagnostic>();
        var disruptors = ships.SelectMany(s => s.Modules).Where(m => m.Kind == ModuleKind.TrackingDisruption)
            .GroupBy(m => m.Target!).ToDictionary(g => g.Key, g => g.Count());
        for (var s = 0; s < ships.Count; s++)
        {
            var ship = ships[s];
            var admitted = new List<CombatModuleInput>();
            foreach (var module in ship.Modules)
            {
                if (module.Target is null) { admitted.Add(module); continue; }
                var fit = fits[ship.Id];
                var item = fit.Items.First(i => i.Path == module.Id);
                var effect = fit.Data.TypeEffects(fit.Data.Type(item.TypeId)).ToArray()
                    .First(e => e.IsDefault).EffectId;
                var target = ships.FirstOrDefault(s => s.Id == module.Target);
                if (target is null)
                    throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + module.Id + "/target");
                var hull = fits[target.Id].Evaluate().Items["ship"];
                var receiver = module.Kind switch
                {
                    ModuleKind.StasisWeb => 2115, ModuleKind.TargetPainter => 2114,
                    ModuleKind.SensorDamp => 2112, ModuleKind.TrackingDisruption => 2113,
                    ModuleKind.RemoteRepair or ModuleKind.RemoteCapacitor => 2116, _ => 0,
                };
                var rejected = receiver != 0 && (hull[receiver] != 1 || hull[872] != 0);
                if (module.Kind is ModuleKind.SensorDamp or ModuleKind.TrackingDisruption)
                    rejected |= ship.Velocity != Vec3.Zero || target.Velocity != Vec3.Zero
                        || (ship.Position - target.Position).Length() > module.Range;
                if (module.Kind == ModuleKind.Ecm)
                    rejected |= Enumerable.Range(208, 4).Count(a => hull[a] > 0) != 1
                        || hull[2253] is < 0 or > 1;
                var sharedDisruption = module.Kind == ModuleKind.TrackingDisruption && disruptors[module.Target] > 1;
                rejected |= sharedDisruption;
                rejected |= module.Kind == ModuleKind.Nos &&
                    fits[ship.Id].Evaluate().Items[module.Id].GetValueOrDefault(1945) != 0;
                rejected |= module.Kind is ModuleKind.RemoteRepair or ModuleKind.RemoteCapacitor
                    && (target.Team != ship.Team || hull[854] != 0);
                if (module.Kind == ModuleKind.RemoteRepair)
                {
                    var distance = (ship.Position - target.Position).Length();
                    rejected |= distance > module.Range && distance <= module.Range + 3 * module.Falloff;
                    rejected |= module.Falloff != 0 && (ship.Velocity != Vec3.Zero || target.Velocity != Vec3.Zero);
                }
                if (rejected)
                {
                    if (module.Active) failures.Add(new(ship.Id + "/" + item.Path, item.TypeId, effect,
                        sharedDisruption ? "multiple tracking disruptors outside C1-C8 coverage"
                            : "receiver/range outside C1-C8 coverage"));
                }
                else admitted.Add(module);
            }
            ships[s] = ship with { Modules = admitted };
        }
        return failures;
    }

    private static ScenarioFault Unsupported(string ship, FitItem item, int effect, string reason) =>
        new("UNSUPPORTED_MECHANISM", ship + "/" + item.Path,
            new[] { new MechanismDiagnostic(ship + "/" + item.Path, item.TypeId, effect, reason) });

    private static long Us(double ms, string path)
    {
        var us = ms * 1000;
        if (!double.IsFinite(us) || us < 1000 || us > 3_600_000_000 || us != Math.Truncate(us))
            throw new ScenarioFault("UNSUPPORTED_MECHANISM", path + "/cycleUs");
        return checked((long)us);
    }
}
