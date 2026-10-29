using System;
using System.Collections.Generic;
using System.Globalization;
using NEngine.Kernel.Determinism;

namespace NEngine.Dogma.Fit;

public enum DiscreteCapacitorTermination : byte
{
    EmptyLoad, HorizonReached, PeriodicReferenceConvergence, UnaffordablePulse,
    Unavailable, OperationLimit, ReferenceZeroBoundaryUnavailable, NonFiniteOutcome
}

public sealed record DiscreteCapacitorOutcome(DiscreteCapacitorTermination Termination,
    bool? ModelStable, double? ModelStablePercent, double? DepletionTimeSeconds,
    double? FirstUnaffordablePulseSeconds, double SimulatedSeconds, int ProcessedGroupPulses,
    double? LowWatermarkGj, double? HighWatermarkGj);

internal sealed record DiscreteCapacitorGroup(double PeriodMilliseconds, double CostGj);

/// <summary>Pinned Pyfa own-load profile, not a combat scheduler or infinite-horizon proof.</summary>
internal static class DiscreteCapacitorModel
{
    internal const int HorizonMilliseconds = 21_600_000, MaxGroupPulses = 1_000_000;

    internal static DiscreteCapacitorOutcome Unknown(DiscreteCapacitorTermination termination,
        double last = 0, int pulses = 0) => new(termination, null, null, null, null, last / 1000, pulses, null, null);

    internal static DiscreteCapacitorOutcome Run(double capacity, double rechargeMilliseconds,
        IReadOnlyList<DiscreteCapacitorGroup> groups, int maxPulses = MaxGroupPulses,
        DiscreteCapacitorTrace? trace = null)
    {
        trace?.Record(0, capacity, DiscreteCapacitorSamplePhase.Initial);
        if (groups.Count == 0)
            return new(DiscreteCapacitorTermination.EmptyLoad, true, 100, null, null, 0, 0, capacity, capacity);
        var queue = new PriorityQueue<DiscreteCapacitorGroup, (double Time, double Period, double Cost)>();
        long period = 1;
        foreach (var group in groups)
        {
            queue.Enqueue(group, (0, group.PeriodMilliseconds, group.CostGj));
            period = Period(period, group.PeriodMilliseconds);
        }
        double cap = capacity, lowest = capacity, lowestPre = capacity, last = 0;
        double wrapCap = capacity, wrapTime = period, tau = rechargeMilliseconds / 5;
        var pulses = 0;
        var termination = DiscreteCapacitorTermination.HorizonReached;
        while (queue.TryDequeue(out var group, out var priority))
        {
            var now = priority.Time;
            // Pyfa excludes the activation at the exact endpoint, rather than charging it and then stopping.
            if (now >= HorizonMilliseconds) break;
            if (pulses >= maxPulses) return Unknown(DiscreteCapacitorTermination.OperationLimit, last, pulses);
            if (now > last)
            {
                var root = 1 + (DetMath.Sqrt(cap / capacity) - 1) * DetMath.Exp((last - now) / tau);
                cap = root * root * capacity;
                if (!double.IsFinite(cap)) return Unknown(DiscreteCapacitorTermination.NonFiniteOutcome, last, pulses);
                trace?.Record(now, cap, DiscreteCapacitorSamplePhase.Recharge);
            }
            if (now != last)
            {
                if (cap < lowestPre) lowestPre = cap;
                if (now == wrapTime)
                {
                    if (cap >= wrapCap)
                    {
                        termination = DiscreteCapacitorTermination.PeriodicReferenceConvergence;
                        break;
                    }
                    wrapCap = RoundReferenceWrap(cap);
                    wrapTime += period;
                }
            }
            last = now;
            pulses++;
            var beforePayment = cap;
            cap -= group.CostGj;
            if (cap < 0)
            {
                trace?.Record(now, beforePayment, DiscreteCapacitorSamplePhase.UnaffordablePayment);
                return new(DiscreteCapacitorTermination.UnaffordablePulse, false, null, last / 1000,
                    last / 1000, last / 1000, pulses, 0, 0);
            }
            trace?.Record(now, beforePayment, DiscreteCapacitorSamplePhase.BeforePayment);
            trace?.Record(now, cap, DiscreteCapacitorSamplePhase.AfterPayment);
            if (cap < lowest) lowest = cap;
            queue.Enqueue(group, (now + group.PeriodMilliseconds, group.PeriodMilliseconds, group.CostGj));
        }
        // capSim.py maps a zero last-pulse balance to capStable=false without a negative payment.
        // Do not adopt that ambiguous depletion classification as an observed failed activation.
        if (cap == 0) return Unknown(DiscreteCapacitorTermination.ReferenceZeroBoundaryUnavailable, last, pulses);
        var percent = (lowest + lowestPre) / (2 * capacity) * 100;
        if (!double.IsFinite(percent)) return Unknown(DiscreteCapacitorTermination.NonFiniteOutcome, last, pulses);
        if (percent <= 0)
            return Unknown(DiscreteCapacitorTermination.ReferenceZeroBoundaryUnavailable, last, pulses);
        return new(termination, true, Math.Min(100, percent), null, null, last / 1000, pulses, lowest, lowestPre);
    }

    internal static double RoundReferenceWrap(double value)
        // Python round(x,1) rounds the original binary value, not the already rounded double x*10.
        // Fixed-point formatting takes that exact-value path (e.g.0.15->0.1,2.45->2.5).
        => double.Parse(value.ToString("F1", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static long Period(long left, double right)
    {
        // Once LCM reaches the exclusive horizon there can be no wrap observation in this run.
        if (left >= HorizonMilliseconds || right >= HorizonMilliseconds) return HorizonMilliseconds;
        long a = left, b = (long)right;
        while (b != 0) { var remainder = a % b; a = b; b = remainder; }
        return Math.Min(HorizonMilliseconds, left / a * (long)right);
    }
}
