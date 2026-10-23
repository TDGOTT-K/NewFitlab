using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;

// Explicit finite diagnostic, not a product command or a canonical CI replacement.
if (args is not [var revision, var mode] || mode is not ("probe" or "compare")) return 2;
void Emit(object row) => Console.WriteLine(JsonSerializer.Serialize(row));
Emit(new { kind = "setup", revision, mode, utc = DateTimeOffset.UtcNow, Environment.ProcessId,
    machine = Environment.MachineName, runtime = RuntimeInformation.FrameworkDescription,
    Environment.ProcessorCount, Stopwatch.Frequency,
    kernel = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(StateWriter).Assembly.Location))),
    harness = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Assembly.GetExecutingAssembly().Location))) });
try
{
    var data = StaticData.LoadDefault(Environment.CurrentDirectory);
    var fit = Eft.Parse(data, CombatBenchmarkScenario.Eft, SkillProfile.AllFive).Fit!;
    foreach (var small in new[] { true, false })
    {
        var name = small ? "unicode-formula" : "dominix";
        AttributeProgram Build() => small ? CanonicalProbe.Small() : FitCompiler.Compile(data, fit).Program!;
        var times = new List<double>();
        for (var i = 0; i < 21; i++)
        {
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            var fresh = Build();
            var end = Stopwatch.GetTimestamp();
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            times.Add(Stopwatch.GetElapsedTime(start, end).TotalMilliseconds);
            Emit(new { kind = "build", name, i, start, end, allocated, ms = times[^1] });
            if (mode != "compare") continue;
            var state = new AttributeState(fresh);
            allocated = GC.GetAllocatedBytesForCurrentThread();
            start = Stopwatch.GetTimestamp();
            var hash = CanonicalProbe.Hash(state);
            end = Stopwatch.GetTimestamp();
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            Emit(new { kind = "first-hash", name, i, start, end, allocated, hash,
                ms = Stopwatch.GetElapsedTime(start, end).TotalMilliseconds });
            var cache = typeof(AttributeProgram).GetField("canonicalState",
                BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(fresh);
            Emit(new { kind = "retained", name, i,
                payloadBytes = cache is Lazy<byte[]> lazy && lazy.IsValueCreated ? lazy.Value.Length : 0,
                scope = "exact array payload, excludes array/object headers, lazy/delegate and preexisting program" });
        }
        var program = Build();
        var bytes = CanonicalProbe.Bytes(program);
        Emit(new { kind = "encoding", name, bytes = bytes.Length,
            sha256 = Convert.ToHexString(SHA256.HashData(bytes)), counts = CanonicalProbe.Counts(program) });
        var write = typeof(AttributeProgram).GetMethod("WriteState", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action<StateWriter>>(program);
        var current = new AttributeState(program);
        foreach (var full in new[] { false, true })
        {
            string Work()
            {
                using var writer = new StateWriter();
                if (full) current.WriteState(writer); else write(writer);
                return writer.Finish();
            }
            for (var i = 0; i < 10; i++) _ = Work();
            for (var i = 0; i < 21; i++)
            {
                var allocated = GC.GetAllocatedBytesForCurrentThread();
                var start = Stopwatch.GetTimestamp();
                var hash = Work();
                var end = Stopwatch.GetTimestamp();
                allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
                Emit(new { kind = full ? "state-hash" : "program-write", name, i, start, end, allocated, hash,
                    ms = Stopwatch.GetElapsedTime(start, end).TotalMilliseconds });
            }
        }
        // Historical identity + mutable-state sequence, compared across saved A/B binaries.
        var target = 0;
        Emit(new { kind = "parity", name, stage = "initial", hash = CanonicalProbe.Hash(current) });
        current.SetBase(target, 7);
        var handle = current.AddDynamic(target, "dynamic-Ω😀", ModifierOperation.ModAdd, false, 3, -0.0);
        if (program.GuardCount > 0) current.SetGuard(0, true);
        var snapshot = current.Capture();
        Emit(new { kind = "parity", name, stage = "dirty", hash = CanonicalProbe.Hash(current) });
        current.Settle();
        Emit(new { kind = "parity", name, stage = "settled", hash = CanonicalProbe.Hash(current) });
        current.SetDynamicValue(handle, 11);
        current.Settle();
        Emit(new { kind = "parity", name, stage = "dynamic", hash = CanonicalProbe.Hash(current) });
        current.RemoveDynamic(handle);
        current.Settle();
        Emit(new { kind = "parity", name, stage = "removed", hash = CanonicalProbe.Hash(current) });
        current.Restore(snapshot);
        Emit(new { kind = "parity", name, stage = "restore-dirty", hash = CanonicalProbe.Hash(current) });
    }
    for (var i = 0; i < 21; i++)
    {
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        var end = Stopwatch.GetTimestamp();
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Emit(new { kind = "observer", i, start, end, allocated });
    }
    Emit(new { kind = "complete", utc = DateTimeOffset.UtcNow });
    return 0;
}
catch (Exception error)
{
    Emit(new { kind = "failure", utc = DateTimeOffset.UtcNow, error = error.ToString() });
    return 1;
}
