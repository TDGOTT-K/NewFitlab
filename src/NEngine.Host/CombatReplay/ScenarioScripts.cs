using System.Text;
using System.Text.Json;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

/// <summary>Cold script boundary: immutable snapshots in, recorded intents and Memory out.</summary>
internal sealed class ScenarioScripts(ScenarioInput input, ReplayProjection projection, ReplayWorld world,
    double? fixtureSpeed = null) : IDisposable
{
    internal const int SupportedOwnerLimit = 10;
    private readonly Dictionary<string, ScenarioScript> owners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> memory = new(StringComparer.Ordinal);
    private readonly SortedDictionary<int, IReadOnlyDictionary<string, string>> checkpoints = [];
    private readonly ScriptObservation observation = new(projection, world);
    private readonly ScriptObservationJson.Buffer observationBuffer = new();
    private double speed;
    private bool calibrated;
    private IReadOnlyDictionary<string, ScriptSnapshot> observations =
        new Dictionary<string, ScriptSnapshot>(StringComparer.Ordinal);
    internal ScriptTick[] LastTicks { get; private set; } = [];
    internal ScriptRunDiagnostics? LastRun { get; private set; }

    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Bundles(ScenarioInput input)
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var (owner, bundle) in input.Scripts ?? new Dictionary<string, IReadOnlyDictionary<string, string>>())
        {
            if (!input.Teams.Any(t => t.Id == owner))
                throw new ScenarioFault("INVALID_INPUT", "scripts/" + owner);
            ValidateBundle(bundle, "scripts/" + owner);
            result.TryAdd(ReplayJson.Hash(bundle), bundle);
        }
        if ((input.Scripts?.Count ?? 0) > SupportedOwnerLimit)
            throw new ScenarioFault("INVALID_INPUT", "scripts", $"At most {SupportedOwnerLimit} owners");
        return result;
    }

    internal static void ValidateBundle(IReadOnlyDictionary<string, string> bundle, string path,
        string code = "INVALID_INPUT")
    {
        if (bundle is null || !bundle.ContainsKey("main.js")
            || bundle.Any(m => string.IsNullOrEmpty(m.Key) || m.Value is null || m.Key.StartsWith('/')
                || m.Key.Contains('\\') || m.Key.Split('/').Any(p => p is "" or "." or "..")))
            throw new ScenarioFault(code, path);
    }

    internal static void ValidateSource(IReadOnlyDictionary<string, string> bundle, string path)
    {
        ValidateBundle(bundle, path);
        var json = Encoding.UTF8.GetString(ReplayJson.Bytes(bundle));
        if (!ScriptBundle.IsValid(json)) throw new ScenarioFault("INVALID_INPUT", path);
    }

    internal void Initialize()
    {
        if (input.Scripts is not { Count: > 0 }) return;
        EnsureCalibration();
        foreach (var (owner, bundle) in input.Scripts.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            owners.Add(owner, NewScript(owner, bundle));
            memory.Add(owner, "{}");
        }
    }

    internal ScenarioScript PrepareReplacement(string owner, IReadOnlyDictionary<string, string> bundle)
    {
        EnsureCalibration();
        var json = Encoding.UTF8.GetString(ReplayJson.Bytes(bundle));
        var seed = System.Security.Cryptography.SHA256.HashData(ReplayJson.Bytes(new { input.Seed, owner }));
        var replacement = new ScenarioScript(json,
            System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(seed), speed);
        return replacement;
    }

    internal bool CanIntroduceOwner(string owner, IReadOnlyDictionary<string, ScenarioScript> pending)
    {
        if (owners.ContainsKey(owner) || pending.ContainsKey(owner)) return true;
        var count = owners.Count;
        foreach (var pendingOwner in pending.Keys)
            if (!owners.ContainsKey(pendingOwner)) count++;
        return count < SupportedOwnerLimit;
    }

    internal void Activate(string owner, ScenarioScript replacement)
    {
        if (!memory.ContainsKey(owner)) memory.Add(owner, "{}");
        replacement.Commit(memory[owner]);
        if (owners.Remove(owner, out var previous)) previous.Dispose();
        owners.Add(owner, replacement);
    }

    // Called only by the simulation writer at a completed boundary, under the session's publication lock.
    // Readers never construct projections or touch the live kernel/metadata while the next tick advances.
    internal void Publish(ReplayFrame frame) => observations = input.Teams.ToDictionary(t => t.Id,
        t => observation.Build(t.Id, frame), StringComparer.Ordinal);
    internal ScriptSnapshot Observation(string owner) => observations[owner];

    internal (IReadOnlyList<object> Records, IReadOnlyDictionary<string, IReadOnlyList<ReplayCommand>> Commands)
        Run()
    {
        var diagnostic = LastRun = BenchmarkDiagnostics.Enabled ? new ScriptRunDiagnostics(owners.Count) : null;
        var records = new List<object>();
        var commands = new Dictionary<string, IReadOnlyList<ReplayCommand>>(StringComparer.Ordinal);
        var ordered = owners.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
        var snapshots = ordered.Select(pair => observationBuffer.Text(Observation(pair.Key))).ToArray();
        if (diagnostic is not null)
        {
            diagnostic.SnapshotAllocatedBytes = GC.GetAllocatedBytesForCurrentThread()
                - diagnostic.SnapshotAllocatedBefore;
            diagnostic.ProcessCpuAfterSnapshot = ScriptRunDiagnostics.ProcessCpuTicks();
            diagnostic.CaptureSnapshotCpuAfter();
            diagnostic.SnapshotDoneAt = System.Diagnostics.Stopwatch.GetTimestamp();
        }
        var results = new ScriptTick[ordered.Length];
        if (diagnostic is not null) diagnostic.ParallelEnteredAt = System.Diagnostics.Stopwatch.GetTimestamp();
        Parallel.For(0, ordered.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 },
            i =>
            {
                var thread = diagnostic is null ? 0 : Environment.CurrentManagedThreadId;
                var entered = diagnostic is null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
                results[i] = ordered[i].Value.Tick(snapshots[i], diagnostic is not null);
                // Callback tail, before the indexed record write; not an OS/scheduler completion event.
                if (diagnostic is not null)
                    diagnostic.Owners[i] = new(ordered[i].Key, entered,
                        System.Diagnostics.Stopwatch.GetTimestamp(), thread);
            });
        if (diagnostic is not null) diagnostic.ParallelJoinedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        if (BenchmarkDiagnostics.Enabled) LastTicks = results;
        for (var i = 0; i < ordered.Length; i++)
        {
            var (owner, script) = ordered[i];
            var result = results[i];
            IReadOnlyList<ReplayCommand> intents = [];
            string? next = null;
            IReadOnlyList<string> logs = result.Error is null ? [] : [result.Error];
            var fault = result.Limited ? "TIMEOUT" : result.Error;
            if (!result.Limited && result.Serialized is { } serialized)
            {
                using var output = JsonDocument.Parse(serialized);
                intents = output.RootElement.GetProperty("commands")
                    .Deserialize<ReplayCommand[]>(Fitting.FitEvalContract.Json)!
                    // Use the admitted execution-time gate: same-batch unlocks can release capacity.
                    .Select(c => c.Action is "lock" or "unlock" ? c with { TimeUs = world.World.TimeUs + 1 } : c)
                    .ToArray();
                next = output.RootElement.GetProperty("memory").GetString();
                logs = output.RootElement.GetProperty("logs").Deserialize<string[]>()!;
                fault = output.RootElement.GetProperty("fault").GetString();
            }
            if (next is not null && Encoding.UTF8.GetByteCount(next) > 2 * 1024 * 1024)
            { next = null; fault = "MEMORY_LIMIT"; logs = logs.Append(fault).ToArray(); }
            var changed = next is not null && next != memory[owner];
            if (next is not null) { memory[owner] = next; script.Commit(next); }
            records.Add(new { owner, cpuUsed = result.UsedMs, cpuLimit = 20, bucket = script.Bucket,
                logs, fault, memory = changed ? (object)new { op = "set", value = next } : new { op = "keep" } });
            commands.Add(owner, intents);
        }
        var completed = (records.AsReadOnly(), commands);
        if (diagnostic is not null) diagnostic.ResultsDoneAt = System.Diagnostics.Stopwatch.GetTimestamp();
        return completed;
    }

    internal string Memory(string owner) => memory.GetValueOrDefault(owner, "{}");

    internal object Checkpoint(int tick)
    {
        if (!checkpoints.TryGetValue(tick, out var captured))
        {
            captured = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(
                new Dictionary<string, string>(memory, StringComparer.Ordinal));
            checkpoints.Add(tick, captured);
        }
        return new { type = "checkpoint", tick, memory = captured };
    }

    private void EnsureCalibration()
    {
        if (calibrated) return;
        speed = fixtureSpeed ?? CpuCalibration.ReferenceMs / CpuCalibration.Measure();
        calibrated = true;
    }

    private ScenarioScript NewScript(string owner, IReadOnlyDictionary<string, string> bundle)
    {
        var seed = System.Security.Cryptography.SHA256.HashData(ReplayJson.Bytes(new { input.Seed, owner }));
        return new(Encoding.UTF8.GetString(ReplayJson.Bytes(bundle)),
            System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(seed), speed);
    }

    public void Dispose()
    {
        foreach (var owner in owners.Values) owner.Dispose();
        observationBuffer.Release();
    }
}
