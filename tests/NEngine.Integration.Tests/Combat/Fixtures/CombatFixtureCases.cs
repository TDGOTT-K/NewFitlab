namespace NEngine.Integration.Tests.Combat.Fixtures;

/// <summary>One frozen duel. Fits are pinned examples/eve files at the frozen commit; numbers are fractions.</summary>
internal sealed record CombatFixtureCase(string Id, string Scope, int HorizonSeconds,
    CombatFixturePilot Alpha, CombatFixturePilot Zeta);

internal sealed record CombatFixturePilot(string Fit, double X, double Shield, double Armor, double Hull,
    double Capacitor, int Loaded, int Reserve);

/// <summary>
/// The fixed corpus of the combat vertical slice. Each case is chosen to reach specific frozen branches;
/// the capture tool rejects any case that reaches behavior outside the slice (destruction, motion, effects).
/// </summary>
internal static class CombatFixtureCases
{
    internal static readonly CombatFixtureCase[] All =
    [
        new("rifter-duel-close",
            "Hits, wrecking candidates, shield recharge, cycle-end reload and end-timing armor repair.",
            20, new("rifter-local-armor", 0, 1, .5, 1, 1, 3, 200), new("rifter", 2500, .3, .2, .15, 1, 3, 200)),
        new("rifter-duel-falloff",
            "Deep falloff: misses and low-quality hits; no reload; repair at full capacitor.",
            20, new("rifter-local-armor", 0, .6, .4, 1, 1, 40, 0), new("rifter", 9000, .8, .6, 1, 1, 40, 0)),
        new("rifter-long-range-low-capacitor",
            "Inside lock range, far past falloff: rare hits are wrecking; low capacitor: INSUFFICIENT_CAPACITOR retry.",
            20, new("rifter-local-armor", 0, 1, .3, 1, .1, 20, 0), new("rifter", 20000, 1, 1, 1, 1, 20, 0)),
        new("rifter-empty-magazine",
            "No reserve: NO_AMMO deactivates the turret; the repairer keeps cycling.",
            12, new("rifter-local-armor", 0, 1, .2, 1, 1, 2, 0), new("rifter", 1500, 1, 1, 1, 1, 1, 0)),
    ];
}
