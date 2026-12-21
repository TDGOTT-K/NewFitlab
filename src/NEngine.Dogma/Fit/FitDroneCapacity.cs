using System;

namespace NEngine.Dogma.Fit;

/// <summary>The existing fit-order allocation, shared by ordinary stats and selected-source projections.</summary>
internal struct FitDroneCapacity(double maxActive, double bandwidth)
{
    public double RemainingCount { get; private set; } = maxActive;
    public double RemainingBandwidth { get; private set; } = bandwidth;

    public double Take(int requested, double cost)
    {
        var count = Math.Min(requested, RemainingCount);
        if (cost > 0) count = Math.Min(count, Math.Floor(RemainingBandwidth / cost));
        RemainingCount -= count;
        RemainingBandwidth -= count * cost;
        return count;
    }
}
