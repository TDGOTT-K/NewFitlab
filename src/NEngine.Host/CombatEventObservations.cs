namespace NEngine.Host;

/// <summary>Fixture event-counter contract, shared with the frozen capture adapter.
/// Schema 1 is fixed: new runtime events require a new fixture schema before they become observations.</summary>
public static class CombatEventObservations
{
    public static IReadOnlyList<string> Kinds(int schemaVersion) => schemaVersion switch
    {
        1 => Version1,
        2 => Version1,
        3 => Version3,
        4 => Version4,
        5 => Version5,
        6 => Version6,
        7 => Version6,
        8 => Version6,
        16 => Version6,
        17 => Version5,
        9 => Version9,
        10 => Version10,
        11 => Version10,
        13 => Version10,
        14 => Version10,
        15 => Version1,
        12 => Version10,
        _ => throw new InvalidDataException("Unsupported combat observation schema."),
    };

    private static IReadOnlyList<string> Version1 { get; } = Array.AsReadOnly(new[]
    {
        "Activated", "ActivationFailed", "AmmunitionConsumed", "WeaponSampled", "TurretResolved",
        "ReloadStarted", "ReloadCompleted", "RepairScheduled", "RepairApplied", "RepairCancelled",
        "DamageRequested", "DamageAdjusted", "LayeredDamageResolved",
    });

    private static IReadOnlyList<string> Version3 { get; } = Array.AsReadOnly(Version1.Concat(new[]
    {
        "MissileLaunched", "MissileAdvanced", "MissileImpacted", "MissileExpired", "MissileApplicationResolved",
    }).ToArray());

    private static IReadOnlyList<string> Version4 { get; } = Array.AsReadOnly(Version1.Concat(new[]
    {
        "DroneStateChanged",
    }).ToArray());

    private static IReadOnlyList<string> Version5 { get; } = Array.AsReadOnly(Version1.Concat(new[]
    {
        "ShipDestroyed", "LockLost", "CommandAccepted", "CommandRejected",
    }).ToArray());

    private static IReadOnlyList<string> Version6 { get; } = Array.AsReadOnly(Version1.Concat(new[]
    {
        "EnergyResolved",
    }).ToArray());

    private static IReadOnlyList<string> Version9 { get; } = Array.AsReadOnly(Version1.Concat(new[]
    {
        "EffectAttempted", "EffectStarted", "EffectEnded", "LockLost",
    }).ToArray());

    private static IReadOnlyList<string> Version10 { get; } = Array.AsReadOnly(Version9.Concat(new[]
    {
        "CommandAccepted", "CommandRejected",
    }).ToArray());

    /// <summary>Cumulative counts include zero for declared kinds; other journal kinds are not observations.</summary>
    public static void Project(IReadOnlyList<string> kinds, string prefix,
        IReadOnlyDictionary<string, int> counts, IDictionary<string, double> stats)
    {
        foreach (var kind in kinds)
            stats[prefix + "events/" + kind] = counts.GetValueOrDefault(kind);
    }
}
