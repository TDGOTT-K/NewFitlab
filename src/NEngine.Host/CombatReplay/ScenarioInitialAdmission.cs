using NEngine.Dogma.Fit;
using NEngine.Data;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host.CombatReplay;

internal sealed record AdmittedScenarioShip(ScenarioShip Ship, InitialShipState State)
{
    internal string Id => Ship.Id;
    internal string Team => Ship.Team;
    internal FitEvalRequest Fit => Ship.Fit;
    internal Vec3 Position => State.Position;
    internal Vec3 Velocity => State.Velocity;
    internal double Shield => State.Fractions.Shield;
    internal double Armor => State.Fractions.Armor;
    internal double Hull => State.Fractions.Hull;
    internal double Capacitor => State.Fractions.Capacitor;
    internal IReadOnlyDictionary<string, ScenarioSupply> Supplies => State.Supplies;
}

internal static class ScenarioInitialAdmission
{
    internal static AdmittedScenarioShip[] Prepare(StaticData data, ScenarioInput input, ReplayInitialState initial)
    {
        if (initial.Ships.Count != input.Ships.Count || initial.Ships.Select(s => s.Id).Distinct().Count()
            != initial.Ships.Count) throw new ScenarioFault("INVALID_INPUT", "initialState/ships");
        var result = new List<AdmittedScenarioShip>();
        foreach (var ship in input.Ships)
        {
            var state = initial.Ships.FirstOrDefault(s => s.Id == ship.Id)
                ?? throw new ScenarioFault("INVALID_INPUT", ship.Id);
            if (state.Locks.Count > 4 || state.Locks.Distinct().Count() != state.Locks.Count
                || state.Locks.Any(t => t == ship.Id || !input.Ships.Any(s => s.Id == t)))
                throw new ScenarioFault("INVALID_INPUT", ship.Id + "/locks");
            if (state.Modules.Count != ship.Fit.Modules.Count
                || state.Modules.Select(m => m.Path).Distinct().Count() != state.Modules.Count)
                throw new ScenarioFault("INVALID_INPUT", ship.Id + "/modules");
            if (state.Drones.Count != ship.Fit.Drones.Count
                || state.Drones.Select(d => d.Path).Distinct().Count() != state.Drones.Count)
                throw new ScenarioFault("INVALID_INPUT", ship.Id + "/drones");
            foreach (var module in state.Modules)
            {
                var request = ship.Fit.Modules.FirstOrDefault(m => ScenarioBuilder.Path(m) == module.Path);
                if (request is null)
                    throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + module.Path);
                if (data.TryGetType(request.TypeId, out var type))
                {
                    if (!FitModuleStates.Accepts(data, type, module.State))
                        throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + module.Path, "Invalid module state");
                    if (module.TargetId is not null)
                    {
                        var effects = data.TypeEffects(type).ToArray();
                        var effect = effects.FirstOrDefault(e => e.IsDefault);
                        var kind = effects.Any(e => e.IsDefault) ? ReplayMechanisms.Kind(effect.EffectId) : null;
                        var targetable = effects.Any(e => e.IsDefault && data.Effect(e.EffectId).Category
                            is EffectCategory.Active or EffectCategory.Target or EffectCategory.Area);
                        if ((!targetable && kind is null) || kind is ModuleKind.LocalRepair or ModuleKind.Injection)
                            throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + module.Path + "/target");
                    }
                }
                Target(module.Path, module.TargetId);
            }
            foreach (var drone in state.Drones)
            {
                var group = ship.Fit.Drones.FirstOrDefault(d => "drone:" + d.Index == drone.Path);
                if (group is null || drone.State < 0 || drone.State > group.Count)
                    throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + drone.Path);
                Target(drone.Path, drone.TargetId);
            }
            foreach (var (path, supply) in state.Supplies)
                if (!ship.Fit.Modules.Any(m => ScenarioBuilder.Path(m) == path && m.ChargeTypeId is not null)
                    || supply is null || supply.Loaded < 0 || supply.Reserve < 0)
                    throw new ScenarioFault("INVALID_INPUT", ship.Id + "/supplies/" + path);
            var fit = ship.Fit with
            {
                Modules = ship.Fit.Modules.Select(m => m with
                    { State = state.Modules.Single(s => s.Path == ScenarioBuilder.Path(m)).State }).ToArray(),
                Drones = ship.Fit.Drones.Select(d => d with
                    { Active = state.Drones.Single(s => s.Path == "drone:" + d.Index).State }).ToArray(),
            };
            result.Add(new(ship with { Fit = fit }, state));
            void Target(string path, string? target)
            {
                if (target is not null && !state.Locks.Contains(target))
                    throw new ScenarioFault("INVALID_INPUT", ship.Id + "/" + path + "/target");
            }
        }
        return result.ToArray();
    }
}
