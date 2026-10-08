namespace NEngine.Host;

internal static class CombatBenchmarkFits
{
    // The repairer is low:0 for armor fits and med:0 for the shield fit.
    internal static string Eft(int kind) => kind switch
    {
        0 => CombatBenchmarkScenario.Eft,
        1 => """
            [Rifter, benchmark-armor-projectile]
            Small Armor Repairer II
            Damage Control II
            Capacitor Power Relay II
            Capacitor Power Relay II

            Cap Recharger II
            Cap Recharger II
            Cap Recharger II

            125mm Gatling AutoCannon II, Fusion S
            125mm Gatling AutoCannon II, Fusion S
            125mm Gatling AutoCannon II, Fusion S
            """,
        2 => """
            [Rupture, benchmark-armor-projectile]
            Medium Armor Repairer II
            Multispectrum Energized Membrane II
            Damage Control II
            Capacitor Power Relay II
            Capacitor Power Relay II

            Cap Recharger II
            Cap Recharger II
            Cap Recharger II
            Cap Recharger II

            220mm Vulcan AutoCannon II, Barrage M
            220mm Vulcan AutoCannon II, Barrage M
            220mm Vulcan AutoCannon II, Barrage M
            220mm Vulcan AutoCannon II, Barrage M
            """,
        3 => """
            [Moa, benchmark-shield-hybrid]
            Capacitor Power Relay II
            Capacitor Power Relay II
            Capacitor Power Relay II
            Capacitor Power Relay II

            Small Shield Booster II
            Cap Recharger II
            Cap Recharger II
            Cap Recharger II
            Cap Recharger II

            Dual 150mm Railgun II, Lead Charge M
            Dual 150mm Railgun II, Lead Charge M
            Dual 150mm Railgun II, Lead Charge M
            Dual 150mm Railgun II, Lead Charge M
            """,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
