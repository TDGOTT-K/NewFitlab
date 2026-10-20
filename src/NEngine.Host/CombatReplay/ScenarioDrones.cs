using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioDrones
{
    internal static void Add(ScenarioInput input, AdmittedScenarioShip[] ships, List<CombatShipInput> bodies,
        IReadOnlyDictionary<string, CompiledFit> fits)
    {
        foreach (var ship in ships)
        {
            var fit = fits[ship.Id];
            var values = fit.Evaluate().Items;
            foreach (var group in ship.Fit.Drones)
            {
                // Utility drones may remain in the bay, but have no admitted combat runtime body.
                if (group.Active == 0 && fit.Data.Type(group.TypeId).GroupId != 100) continue;
                var path = "drone:" + group.Index;
                var target = ship.State.Drones.Single(d => d.Path == path).TargetId;
                if (ship.Velocity != Vec3.Zero || fit.Data.Type(group.TypeId).GroupId != 100)
                    throw new ScenarioFault("UNSUPPORTED_MECHANISM", ship.Id + "/" + path);
                var a = values[path];
                double A(int attr) => a.GetValueOrDefault(attr, fit.Data.Attribute(attr).DefaultValue);
                CombatLayerInput Layer(int hp, int em, int ex, int ki, int th) =>
                    new(A(hp), A(hp), new(A(em), A(ex), A(ki), A(th)));
                var profile = new DamageVector(A(114), A(116), A(117), A(118));
                for (var i = 0; i < group.Count; i++)
                {
                    var deployed = i < group.Active;
                    var memberTarget = deployed ? target : null;
                    var id = ship.Id + "/" + path + "/" + i;
                    if (input.Ships.Any(s => s.Id == id)) throw new ScenarioFault("INVALID_INPUT", id);
                    var weapon = new CombatModuleInput("attack", ModuleKind.Turret, false, memberTarget,
                        profile.Total * A(64), checked((long)(A(51) * 1000)), A(54), 0, profile,
                        A(160), A(620), A(158));
                    bodies.Add(new(id, ship.Team, ship.Position, Vec3.Zero, A(552), A(76), 1,
                        A(482), A(55) / 1000, A(482), A(479) / 1000,
                        Layer(263, 271, 272, 273, 274), Layer(265, 267, 268, 269, 270),
                        Layer(9, 113, 111, 109, 110), [], [weapon],
                        Drone: new(ship.Id, memberTarget, long.MaxValue,
                            A(1272), A(37), A(508), A(4), A(70), A(665), A(416), 100, 100, path,
                            deployed ? "deployed" : "in_bay")));
                }
            }
        }
    }
}
