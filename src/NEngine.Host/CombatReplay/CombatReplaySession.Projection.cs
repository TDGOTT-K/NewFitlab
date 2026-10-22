using System.Diagnostics;
using NEngine.Kernel.Runtime;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

public sealed partial class CombatReplaySession
{
    internal (int Slots, int RuntimeModules, int MatchedSlots, int DroneWeapons) ModuleProjectionCounts =>
        projection.ModuleProjectionCounts;

    internal Action<double, long>? MeasureProjection { get; set; }
    internal Action<double, long, int>? MeasureModules
    {
        get => projection.MeasureModules;
        set => projection.MeasureModules = value;
    }

    private ReplayFrame ProjectFrame(int tick, DomainEvent[] events, IReadOnlyList<RecordedCommand> commands,
        IReadOnlyList<(RecordedCommand Command, string? Reason)> rejections)
    {
        var measure = MeasureProjection;
        if (measure is null) return projection.Frame(tick, events, commands, rejections);
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var startedAt = Stopwatch.GetTimestamp();
        var frame = projection.Frame(tick, events, commands, rejections);
        measure(Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
            GC.GetAllocatedBytesForCurrentThread() - allocatedBefore);
        return frame;
    }
}
