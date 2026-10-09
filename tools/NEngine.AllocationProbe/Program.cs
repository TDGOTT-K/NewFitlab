using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// Standalone diagnosis for #226; no engine, test framework or profiler in the measured empty interval.
// Run: dotnet run --project tools/NEngine.AllocationProbe -c Release
// Exit 1 reproduces the background-GC counter problem; exit 2 indicates a failed measurement control.
const int controls = 32, samples = 192;
var empty = new long[controls];
var positive = new long[controls];
var background = new long[samples];
var isolated = new long[samples];
var isolatedPositive = new long[controls];
for (var i = 0; i < controls; i++)
{
    empty[i] = MeasureEmpty();
    positive[i] = MeasurePositive();
}
using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
using var ready = new ManualResetEventSlim();
var requests = 0;
var worker = new Thread(() =>
{
    // Bounded live storage: 16 MiB LOH ring, 2 MiB references, 16 MiB small objects.
    var ring = new byte[16][];
    var roots = new object[262144];
    for (var i = 0; i < roots.Length; i++) roots[i] = AllocatePositive();
    GC.Collect(2, GCCollectionMode.Forced, blocking: true);
    ready.Set();
    for (var i = 0; i < 256 && !stop.IsCancellationRequested; i++)
    {
        ring[i % ring.Length] = new byte[1024 * 1024];
        Interlocked.Increment(ref requests);
        GC.Collect(2, GCCollectionMode.Forced, blocking: false);
        Thread.Sleep(4);
    }
    GC.KeepAlive(roots);
    GC.KeepAlive(ring);
}) { IsBackground = true };
worker.Start();
try
{
    if (!ready.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("GC worker startup.");
    for (var i = 0; i < samples; i++)
    {
        var anchor = AllocatePositive(); // Give the measured thread a real allocation context, outside the interval.
        background[i] = MeasureEmpty();
        GC.KeepAlive(anchor);
    }
}
finally
{
    stop.Cancel();
    if (!worker.Join(TimeSpan.FromSeconds(5))) throw new TimeoutException("GC worker shutdown.");
}
// Match the test fix: enter after setup/warmup and fail if the region cannot be entered or retained.
if (!GC.TryStartNoGCRegion(16 * 1024 * 1024)) throw new InvalidOperationException("No-GC region unavailable.");
try
{
    for (var i = 0; i < samples; i++)
    {
        var anchor = AllocatePositive();
        isolated[i] = MeasureEmpty();
        GC.KeepAlive(anchor);
    }
    for (var i = 0; i < controls; i++) isolatedPositive[i] = MeasurePositive();
}
finally { GC.EndNoGCRegion(); }
Console.WriteLine($"runtime={RuntimeInformation.FrameworkDescription} arch={RuntimeInformation.ProcessArchitecture} " +
    $"server_gc={System.Runtime.GCSettings.IsServerGC} latency={System.Runtime.GCSettings.LatencyMode} " +
    $"requests={requests}");
Print("empty", empty);
Print("positive", positive);
Print("background-empty", background);
Print("no-gc-empty", isolated);
Print("no-gc-positive", isolatedPositive);
return empty.Any(value => value != 0) || isolated.Any(value => value != 0)
    || positive.Any(value => value != 64) || isolatedPositive.Any(value => value != 64) ? 2
    : background.Any(value => value != 0) ? 1 : 0;

static void Print(string name, long[] values) =>
    Console.WriteLine($"{name}: nonzero={values.Count(value => value != 0)}/{values.Length} " +
        $"deltas={string.Join(',', values)}");

[MethodImpl(MethodImplOptions.NoInlining)]
static long MeasureEmpty()
{
    var before = GC.GetAllocatedBytesForCurrentThread();
    Thread.SpinWait(100000);
    return GC.GetAllocatedBytesForCurrentThread() - before;
}

[MethodImpl(MethodImplOptions.NoInlining)]
static long MeasurePositive()
{
    var before = GC.GetAllocatedBytesForCurrentThread();
    var value = AllocatePositive();
    var after = GC.GetAllocatedBytesForCurrentThread();
    GC.KeepAlive(value);
    return after - before;
}

[MethodImpl(MethodImplOptions.NoInlining)]
static object AllocatePositive() => new byte[37];
