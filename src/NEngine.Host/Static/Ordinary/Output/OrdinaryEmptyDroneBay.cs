using NEngine.Admission.NativeFitting;

namespace NEngine.Host.Static.Output;

internal static partial class OrdinaryProjection
{
    private static object? EmptyDroneBay(EveOrdinaryEmptyDroneBay? bay) => bay is null ? null : J(
        ("capacityCubicMeters", N(bay.CapacityCubicMeters)),
        ("bandwidthMegabitsPerSecond", N(bay.BandwidthMegabitsPerSecond)),
        ("maximumActive", bay.MaximumActive), ("controlRangeMeters", N(bay.ControlRangeMeters)),
        ("countRead", Read(bay.CountRead)), ("rangeRead", Read(bay.RangeRead)),
        ("capacityRead", Read(bay.CapacityRead)), ("bandwidthRead", Read(bay.BandwidthRead)),
        ("reads", bay.Reads.Select(Read)));
}
