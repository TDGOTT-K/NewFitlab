using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Integration.Tests.Combat;

/// <summary>Small synthetic worlds for ownership/lifecycle checks, not EVE acceptance fixtures.</summary>
internal static class CombatTestScenarios
{
    internal static CombatModuleInput Gun(string id = "gun", string target = "zeta") =>
        new(id, ModuleKind.Turret, true, target, 100, 1_000_000, 10000, 0, new(1, 0, 0, 0),
            Tracking: 1, SignatureResolution: 40, Falloff: 1000, Ammo: 10, AmmoPerActivation: 1,
            ReloadCapacity: 10, ReloadDurationUs: 1_000_000);

    internal static CombatShipInput Ship(string id, double hull, CombatModuleInput[] modules) =>
        new(id, id, new(id == "alpha" ? 0 : 100, 0, 0), Vec3.Zero, 40, 10000, 1,
            100, 10, 100, 10, new(0, 0, new(1, 1, 1, 1)), new(0, 0, new(1, 1, 1, 1)),
            new(hull, hull, new(1, 1, 1, 1)), id == "alpha" ? ["zeta"] : [], modules);

    internal static CombatScenario Duel(double targetHull = 10000) =>
        new(17, [Ship("alpha", 10000, [Gun()]), Ship("zeta", targetHull, [])]);
}
