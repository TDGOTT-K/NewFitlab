using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Ship(CombatShipInput s, int ordinal, int bodyIndex,
        Dictionary<string, int> bodyIndexById, Dictionary<string, int> shipIndex, ulong seed,
        List<FittedModule> modules, IReadOnlyDictionary<CompiledFit, FitResult> results,
        out ShipDefinition? definition, out string location, int droneOrdinal = -1, StationInput? station = null)
    {
        definition = null;
        location = $"ships[{s.Id}]";
        if (string.IsNullOrEmpty(s.Team)) return CombatAdmissionError.Identity;
        if (s.Motion is null && s.Velocity != Vec3.Zero) return CombatAdmissionError.UnsupportedMotion;
        var motionError = Motion(s.Motion, results, out var motion);
        if (motionError != CombatAdmissionError.None) return motionError;
        if (!Finite(s.Position) || !Finite(s.Velocity) || !Positive(s.SignatureRadius) || !NonNegative(s.LockRange)
            || !Positive(s.DamageTakenMultiplier) || !NonNegative(s.CapacitorCapacity)
            || !Positive(s.CapacitorRechargeSeconds) || !NonNegative(s.Capacitor)
            || s.Capacitor > s.CapacitorCapacity
            || !Positive(s.ShieldRechargeSeconds) || !Layer(s.Shield) || !Layer(s.Armor) || !Layer(s.Hull)
            || s.Hull.Hitpoints <= 0)
            return CombatAdmissionError.Value;
        var fittedDefinition = Fitted(s, seed, results);
        var maxTargets = fittedDefinition?.LockStorageCapacity ?? bodyIndexById.Count - 1;
        if (s.LockedTargets.Count > maxTargets) return CombatAdmissionError.Target;
        var locks = new int[s.LockedTargets.Count];
        for (var i = 0; i < locks.Length; i++)
            if (!bodyIndexById.TryGetValue(s.LockedTargets[i], out locks[i]) || locks[i] == bodyIndex)
                return CombatAdmissionError.Target;
        var fitted = new CombatModuleInput[s.Modules.Count];
        for (var i = 0; i < fitted.Length; i++) fitted[i] = s.Modules[i];
        Array.Sort(fitted, (a, b) => string.CompareOrdinal(a.Id, b.Id));
        for (var i = 0; i < fitted.Length; i++)
        {
            location = $"ships[{s.Id}].modules[{fitted[i].Id}]";
            if (string.IsNullOrEmpty(fitted[i].Id) || (i > 0 && fitted[i].Id == fitted[i - 1].Id))
                return CombatAdmissionError.Identity;
            var error = Module(fitted[i], s.Id, ordinal, shipIndex, seed, out var module,
                s.Drone is not null, droneOrdinal,
                allowUntargeted: s.SessionFit is not null || s.Drone?.InitialStatus is not null);
            if (error != CombatAdmissionError.None) return error;
            if (s.SessionFit is { RuntimeStates: true } fit)
            {
                foreach (var item in fit.Items)
                    if (item.Path == (fitted[i].FitPath ?? fitted[i].Id) && item.Kind == Dogma.Fit.ItemKind.Module)
                    {
                        module = module with { Online = item.State != Dogma.Fit.ModuleState.Offline,
                            LiveSource = LiveSourceAdmission.Build(fit, item, module.Kind) };
                        if (fittedDefinition!.Thermal is { } thermal)
                            for (var t = 0; t < thermal.Members.Length; t++)
                                if (thermal.Members[t].Item == item.Index) module = module with { ThermalMember = t };
                        if (module.Kind == ModuleKind.Turret && item.Other >= 0)
                        {
                            var values = results[fit].Items[item.Path + "/charge"];
                            var damage = values[114] + values[116] + values[117] + values[118];
                            module = module with { LiveWeapon = new(fit.Slots[new(item.Index, 51)],
                                fit.Slots[new(item.Index, 6)], fit.Slots[new(item.Index, 64)], damage) };
                        }
                    }
            }
            modules.Add(module);
        }
        location = "";
        FitResult? Result(CompiledFit? fit) => fit is null ? null : results[fit];
        definition = new ShipDefinition(s.Id, s.Team, s.Position, s.Velocity, s.SignatureRadius, s.LockRange,
            s.DamageTakenMultiplier, new(s.CapacitorCapacity, s.CapacitorRechargeSeconds), s.Capacitor,
            new(s.Shield.Capacity, s.ShieldRechargeSeconds), LayerOf(s.Shield), LayerOf(s.Armor), LayerOf(s.Hull),
            locks, motion, Result(s.SessionFit ?? s.NeutralizerFit ?? s.NosFit)?.Items["ship"][2045] ?? 1,
            s.EcmFit is null ? null : Receiver(results[s.EcmFit]),
            fittedDefinition, Result(s.SessionFit ?? s.DampFit)?.Items["ship"][2112] ?? 1,
            Result(s.SessionFit ?? s.WebFit)?.Items["ship"][37] ?? 0, Station(s, station, results));
        return CombatAdmissionError.None;
    }

    private static bool Layer(CombatLayerInput l) => NonNegative(l.Capacity) && l.Hitpoints >= 0
        && l.Hitpoints <= l.Capacity && NonNegativeVector(l.Resonances);

    private static LayerDefinition LayerOf(CombatLayerInput l) => new(l.Capacity, l.Hitpoints, l.Resonances);
    private static bool Positive(double x) => double.IsFinite(x) && x > 0;
    private static bool NonNegative(double x) => double.IsFinite(x) && x >= 0;
    private static bool Finite(Vec3 v) => double.IsFinite(v.X) && double.IsFinite(v.Y) && double.IsFinite(v.Z);
    private static bool NonNegativeVector(DamageVector v) =>
        NonNegative(v.Em) && NonNegative(v.Explosive) && NonNegative(v.Kinetic) && NonNegative(v.Thermal);
}
