namespace NEngine.Host;

/// <summary>Fixture event-counter contract, shared with the frozen capture adapter.
/// Schema 1 is fixed: new runtime events require a new fixture schema before they become observations.</summary>
public static class CombatEventObservations
{
    public static IReadOnlyList<string> Kinds(int schemaVersion) => schemaVersion switch
    {
        1 => Version1,
        2 => Version1,
        _ => throw new InvalidDataException("Unsupported combat observation schema."),
    };

    private static IReadOnlyList<string> Version1 { get; } = Array.AsReadOnly(new[]
    {
        "Activated", "ActivationFailed", "AmmunitionConsumed", "WeaponSampled", "TurretResolved",
        "ReloadStarted", "ReloadCompleted", "RepairScheduled", "RepairApplied", "RepairCancelled",
        "DamageRequested", "DamageAdjusted", "LayeredDamageResolved",
    });

    /// <summary>Cumulative counts include zero for declared kinds; other journal kinds are not observations.</summary>
    public static void Project(IReadOnlyList<string> kinds, string prefix,
        IReadOnlyDictionary<string, int> counts, IDictionary<string, double> stats)
    {
        foreach (var kind in kinds)
            stats[prefix + "events/" + kind] = counts.GetValueOrDefault(kind);
    }
}
