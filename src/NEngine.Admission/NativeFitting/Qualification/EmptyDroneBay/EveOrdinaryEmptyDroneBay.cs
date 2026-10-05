namespace NEngine.Admission.NativeFitting;

/// <summary>The completed empty-bay projection, retaining its four original logical reads.</summary>
public sealed class EveOrdinaryEmptyDroneBay
{
    internal EveOrdinaryEmptyDroneBay(int maximumActive, EveNativeQualificationRead count,
        EveNativeQualificationRead range, EveNativeQualificationRead capacity, EveNativeQualificationRead bandwidth)
    {
        CapacityCubicMeters = capacity.Value!.Value;
        BandwidthMegabitsPerSecond = bandwidth.Value!.Value;
        MaximumActive = maximumActive;
        ControlRangeMeters = range.Value!.Value;
        CountRead = count; RangeRead = range; CapacityRead = capacity; BandwidthRead = bandwidth;
        Reads = Array.AsReadOnly(new[] { count, range, capacity, bandwidth });
    }

    public double CapacityCubicMeters { get; }
    public double BandwidthMegabitsPerSecond { get; }
    public int MaximumActive { get; }
    public double ControlRangeMeters { get; }
    public EveNativeQualificationRead CountRead { get; }
    public EveNativeQualificationRead RangeRead { get; }
    public EveNativeQualificationRead CapacityRead { get; }
    public EveNativeQualificationRead BandwidthRead { get; }
    public IReadOnlyList<EveNativeQualificationRead> Reads { get; }
}
