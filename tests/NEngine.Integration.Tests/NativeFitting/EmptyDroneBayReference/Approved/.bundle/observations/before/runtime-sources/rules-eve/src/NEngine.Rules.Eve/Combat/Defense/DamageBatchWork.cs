namespace NEngine.Rules.Eve.Combat.Defense;

/// <summary>Cumulative diagnostic work, not game state. Restores do not rewind these counters.</summary>
public readonly record struct DamageBatchWork(long Batches, long Hits, long Targets, long Comparisons);

internal sealed class DamageBatchCounters
{
    internal long Batches;
    internal long Hits;
    internal long Targets;
    internal long Comparisons;

    internal DamageBatchWork Read() => new(Batches, Hits, Targets, Comparisons);
}
