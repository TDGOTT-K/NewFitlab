using System;

namespace NEngine.Dogma.Fit;

/// <summary>The existing fit-order allocation, shared by ordinary stats and selected-source projections.</summary>
internal struct FitDroneCapacity(double maxActive, double bandwidth)
{
    private double remainingCount = maxActive;
    private double remainingBandwidth = bandwidth;

    public double Take(int requested, double cost)
    {
        var count = Math.Min(requested, remainingCount);
        if (cost > 0) count = Math.Min(count, Math.Floor(remainingBandwidth / cost));
        remainingCount -= count;
        remainingBandwidth -= count * cost;
        return count;
    }
}
