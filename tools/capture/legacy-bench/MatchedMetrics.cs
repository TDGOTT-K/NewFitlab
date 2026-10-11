using System.Diagnostics;

// Shared by both external adapters. No hash, event projection, JSON or output inside either timed scope.
internal sealed class MatchedMetrics(int ships)
{
    internal BenchObservation[] Observations { get; } = new BenchObservation[9 * ships];
    internal double LoopMs { get; private set; }
    internal double ObservationMs { get; private set; }
    internal long LoopBytes { get; private set; }
    internal long ObservationBytes { get; private set; }

    internal void Measure(Action<long> advance, Action<long, int> observe)
    {
        for (var tick = 0; tick <= 8; tick++)
        {
            var time = tick * 1_000_000L;
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            advance(time);
            LoopMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            LoopBytes += GC.GetAllocatedBytesForCurrentThread() - bytes;
            bytes = GC.GetAllocatedBytesForCurrentThread();
            start = Stopwatch.GetTimestamp();
            observe(time, tick * ships);
            ObservationMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            ObservationBytes += GC.GetAllocatedBytesForCurrentThread() - bytes;
        }
    }

    internal MatchedResult Finish(double setupMs, BenchShot[] shots, int damageBatches, double appliedDamage,
        int acquiredLocks)
    {
        double capacitorRecovery = 0, shieldRecovery = appliedDamage;
        for (var i = 0; i < ships; i++)
        {
            var first = Observations[i];
            var last = Observations[8 * ships + i];
            capacitorRecovery += last.Capacitor - first.Capacitor;
            shieldRecovery += last.Shield + last.Armor + last.Hull - first.Shield - first.Armor - first.Hull;
        }
        if (shots.Length != 9 * ships || damageBatches != 3 * ships || appliedDamage <= 0
            || capacitorRecovery <= 0 || shieldRecovery <= 0 || acquiredLocks != 0
            || Observations.Any(o => !o.Locked) || Observations[^1].Activations != 9 || Observations[^1].Ammo != 0)
            throw new InvalidDataException("Matched workload must really fire/damage/recharge with preset locks");
        return new(ships, setupMs, LoopMs, ObservationMs, LoopBytes, ObservationBytes,
            appliedDamage, capacitorRecovery, shieldRecovery, acquiredLocks, Observations, shots, damageBatches);
    }
}

internal readonly record struct BenchObservation(long TimeUs, string Ship, double Shield, double Armor,
    double Hull, double Capacitor, bool Locked, long Activations, int Ammo);
internal readonly record struct BenchShot(long TimeUs, string Ship, string Module, double Damage);
internal sealed record MatchedResult(int Ships, double SetupMs, double LoopMs, double ObservationMs,
    long LoopBytes, long ObservationBytes, double AppliedDamage, double CapacitorRecovery, double ShieldRecovery,
    int AcquiredLocks, BenchObservation[] Observations, BenchShot[] Shots, int DamageBatches);
