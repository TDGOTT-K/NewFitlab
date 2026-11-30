using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

internal static class FittedModules
{
    internal static FittedPreparation<List<CombatModuleInput>> Build(FittedScenario input, FittedShip ship,
        CompiledFit fit, FitResult result)
    {
        var values = result.Items;
        var modules = new List<CombatModuleInput>();
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module) continue;
            var effectId = 0;
            ModuleKind? kind = null;
            foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                if (effect.IsDefault && CombatMechanisms.Kind(effect.EffectId) is { } k)
                { effectId = effect.EffectId; kind = k; }
            if (kind is null) continue;
            if (item.State == ModuleState.Offline && item.Other < 0
                && kind is ModuleKind.Turret or ModuleKind.Missile or ModuleKind.Injection) continue;
            var path = item.Path!;
            double A(int attr) => values[path].GetValueOrDefault(attr, fit.Data.Attribute(attr).DefaultValue);
            var active = item.State >= ModuleState.Active;
            if (CombatMechanisms.Variant(fit, item, kind.Value, effectId, values[path]))
            {
                if (active) return Unsupported(ship.Id, item, effectId, "variant outside C1-C8 runtime coverage");
                // Online-only unsupported actions remain inert; later activation is rejected.
                continue;
            }
            string? target = null;
            foreach (var state in ship.State.Modules)
                if (state.Path == path) target = state.TargetId;
            if (target is not null
                && kind is ModuleKind.LocalRepair or ModuleKind.Injection or ModuleKind.MicroJumpDrive
                    or ModuleKind.Smartbomb)
                return Invalid(ship.Id + "/" + path + "/target");
            if (!FittedModuleParameters.Cycle(A(kind is ModuleKind.Turret or ModuleKind.Missile ? 51 : 73),
                out var cycle))
                return new(null, new(FittedAdmissionError.UnsupportedMechanism, ship.Id + "/" + path + "/cycleUs"));
            var module = FittedModuleParameters.Source(new(path, kind.Value, active, target, 0,
                cycle, A(54), A(6), default, FitPath: path), fit, item, values, effectId,
                input.DurationSeconds * 1_000_000L);
            if (kind == ModuleKind.MicroJumpDrive)
            {
                if (!FittedModuleParameters.Cycle(A(669), out var cooldown) || !double.IsFinite(A(973))
                    || A(973) <= 0 || A(906) != 1 || item.State == ModuleState.Overload)
                    return Unsupported(ship.Id, item, effectId, "drive requires a cold fitted spool and cooldown");
                module = module with { MicroJump = new(cooldown, A(973)) };
            }
            if (kind is ModuleKind.StasisWeb or ModuleKind.TargetPainter)
                module = module with { StopAtUs = input.DurationSeconds * 1_000_000L };
            if (kind is ModuleKind.Turret or ModuleKind.Missile or ModuleKind.Injection)
            {
                var prepared = Loaded(module, item, ship, fit, values);
                if (!prepared.Accepted) return new(null, prepared.Failure);
                module = prepared.Value!;
            }
            modules.Add(module);
        }
        return new(modules, null);
    }

    private static FittedPreparation<CombatModuleInput> Loaded(CombatModuleInput module, FitItem item,
        FittedShip ship, CompiledFit fit, IReadOnlyDictionary<string, Dictionary<int, double>> values)
    {
        var path = item.Path!;
        if (item.Other < 0) return new(null, new(FittedAdmissionError.InvalidInput, ship.Id + "/" + path + "/charge"));
        var charge = fit.Items[item.Other];
        var attributes = values[path];
        var loaded = values[path + "/charge"];
        double C(int a) => loaded.GetValueOrDefault(a, fit.Data.Attribute(a).DefaultValue);
        double A(int a) => attributes.GetValueOrDefault(a, fit.Data.Attribute(a).DefaultValue);
        var capacity = MagazineCapacity.FromVolumes(A(38), C(161));
        var supply = FittedInitial.Supply(ship.State, path) ?? new(capacity, 0);
        if (supply.Loaded < 0 || supply.Reserve < 0 || supply.Loaded > capacity)
            return new(null, new(FittedAdmissionError.InvalidInput, ship.Id + "/supplies/" + path));
        if (!FittedModuleParameters.Cycle(A(1795), out var reload))
            return new(null, new(FittedAdmissionError.UnsupportedMechanism, path + "/cycleUs"));
        if (module.Kind == ModuleKind.Injection)
        {
            if (supply.Reserve > 0)
                return new(null, new(FittedAdmissionError.UnsupportedMechanism, ship.Id + "/" + path,
                    Diagnostics: [new(ship.Id + "/" + path, item.TypeId, 48,
                        "injector reserve/reload outside C1-C8 runtime coverage")]));
            return new(module with { Injection = new(loaded[67], charge.TypeId), Ammo = supply.Loaded,
                AmmoPerActivation = 1, ReloadCapacity = capacity, ReloadDurationUs = reload,
                CapacitorCost = 0, Range = 0 }, null);
        }
        var weapon = FittedModuleParameters.Weapon(module, fit, item, values, module.Kind == ModuleKind.Turret);
        return new(weapon with
        {
            Ammo = supply.Loaded, AmmoPerActivation = 1, ReloadCapacity = capacity,
            ReloadDurationUs = reload, ReloadReserve = supply.Reserve, AutomaticReload = supply.Reserve > 0,
            ReloadChargeTypeId = charge.TypeId,
        }, null);
    }

    private static FittedPreparation<List<CombatModuleInput>> Invalid(string path) =>
        new(null, new(FittedAdmissionError.InvalidInput, path));

    private static FittedPreparation<List<CombatModuleInput>> Unsupported(string ship, FitItem item,
        int effect, string reason) => new(null, new(FittedAdmissionError.UnsupportedMechanism, ship + "/" + item.Path,
            Diagnostics: [new(ship + "/" + item.Path, item.TypeId, effect, reason)]));
}
