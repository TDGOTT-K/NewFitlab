using System.Diagnostics;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

/// <summary>Single-writer in-memory combat core. Transport scheduling and replay files belong above it.</summary>
public sealed partial class CombatReplaySession
{
    private readonly object gate = new();
    private readonly ReplayWorld runtime;
    private readonly ReplayProjection projection;
    private readonly List<ReplayFrame> frames = [];
    private readonly List<TickRecord?> records = [];
    private readonly Dictionary<string, object> operations = new(StringComparer.Ordinal);
    private readonly Queue<string> operationOrder = new();
    private readonly List<(string Owner, ReplayCommand Command, long Reserved)> pending = [];
    private readonly List<PendingReplacement> pendingReplacements = [];
    private readonly Dictionary<string, ScenarioScript> pendingScripts = new(StringComparer.Ordinal);
    private Dictionary<string, IReadOnlyDictionary<string, string>> bundles;
    private readonly ScenarioInput input;
    private readonly ScenarioScripts scripts;
    private Dictionary<string, string> observedMemory = new(StringComparer.Ordinal);
    private bool scriptsDisposed;
    private readonly TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool busy, closing, exhausted, faulted;
    private int canceled;
    private long revision, commandSequence, recordBytes;
    public string SessionId { get; } = Guid.NewGuid().ToString();
    public CombatRuleSet RuleSet { get; }
    public ReplayManifest Manifest => projection.Manifest;
    public int Tick { get { lock (gate) return frames.Count - 1; } }
    public long Revision { get { lock (gate) return revision; } }
    public long RecordBytes { get { lock (gate) return recordBytes; } }
    public ReplayFrame InitialFrame => frames[0];
    public JsonElement OriginalInput { get; }
    public ReplayInitialState InitialState { get; }
    public JsonElement ReplayHeader => replayHeader;
    private JsonElement replayHeader;

    private sealed record PendingReplacement(string Owner, string BundleHash, long Reserved);
    // Benchmark observer only; timings never enter frames, hashes, recording or quota accounting.
    internal Action<double, double>? MeasureTick { get; set; }
    internal ScenarioScriptDiagnostic[] ScriptMeasurements => scripts.LastDiagnostics;
    private CombatReplaySession(ScenarioSetup setup, CombatRuleSet rules, bool executeScripts = false)
    {
        input = setup.Input; RuleSet = rules;
        OriginalInput = JsonSerializer.SerializeToElement(input with { Setup = null }, Fitting.FitEvalContract.Json);
        InitialState = setup.InitialState;
        runtime = new(setup); projection = new(runtime, setup, rules);
        scripts = new(input, projection, runtime);
        runtime.World.AdvanceTo(0);
        var frame = projection.Frame(0, runtime.Kernel.DrainEvents(), [], []);
        bundles = new(ScenarioScripts.Bundles(input), StringComparer.Ordinal);
        replayHeader = Header(bundles);
        // Reserve the maximum footer for v1's bounded duration; preserve this reserve until close/export.
        recordBytes = ReplayJson.Size(replayHeader)
            + ReplayJson.Size(new { type = "tick", tick = 0, frame, record = (object?)null })
            + ReplayJson.Size(new { type = "footer", ticks = 3600,
                finalHash = new string('f', 64), completed = false });
        if (recordBytes >= rules.RecordBudgetBytes)
            throw new ScenarioFault("RECORD_BUDGET_EXHAUSTED", "open",
                new { recordBytes, recordBudgetBytes = rules.RecordBudgetBytes });
        frames.Add(frame); records.Add(null);
        scripts.Publish(frame);
        // No isolate/watchdog or worker exists until the complete initial recording fits the budget.
        if (executeScripts)
        {
            try { scripts.Initialize(); }
            catch { scripts.Dispose(); throw; }
        }
    }

    public static CombatReplaySession Open(StaticData data, ScenarioInput input, CombatRuleSet? rules = null)
    {
        rules ??= new(data);
        rules.RequireData(data);
        // Own the input once at the cold boundary; later caller mutations cannot change the fixed package/header.
        var owned = JsonSerializer.Deserialize<ScenarioInput>(ReplayJson.Bytes(input),
            Fitting.FitEvalContract.Json)!;
        var builder = new ScenarioBuilder(owned);
        var hash = owned.Setup is null ? null
            : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(owned.Setup)));
        return Admit(data, owned, builder, hash, rules);
    }

    /// <summary>Replay verification re-admits recorded state; setup source is never executed here.</summary>
    public static CombatReplaySession FromInitialState(StaticData data, ScenarioInput input,
        ReplayInitialState initialState, string? setupSourceHash, CombatRuleSet? rules = null,
        IReadOnlyList<MechanismDiagnostic>? degraded = null)
    {
        rules ??= new(data);
        rules.RequireData(data);
        if (input.Setup is not null) throw new ScenarioFault("INVALID_INPUT", "input/setup");
        var owned = JsonSerializer.Deserialize<ScenarioInput>(ReplayJson.Bytes(input), Fitting.FitEvalContract.Json)!;
        var state = JsonSerializer.Deserialize<ReplayInitialState>(ReplayJson.Bytes(initialState),
            Fitting.FitEvalContract.Json)!;
        ScenarioInitialAdmission.Prepare(data, owned, state);
        // Re-admit requested states after live opening defaults and explicit setup overrides; do not
        // apply the live defaults again to this normalized source-free input. The recorded state is the
        // normalized runtime result (including offline downgrades), so it must not become the source
        // of degradation diagnostics or allow a forged manifest to alter the engine decision.
        var requested = new ReplayInitialState(state.Ships.Select(s =>
        {
            var ship = owned.Ships.First(x => x.Id == s.Id);
            return s with
            {
                Modules = s.Modules.Select(m => m with
                {
                    State = ship.Fit.Modules.First(x => ScenarioBuilder.Path(x) == m.Path).State,
                }).ToArray(),
                Drones = s.Drones.Select(d => d with
                {
                    State = ship.Fit.Drones.First(x => "drone:" + x.Index == d.Path).Active,
                }).ToArray(),
            };
        }).ToArray());
        var setup = ScenarioAdmission.Compile(data, rules, owned, requested, setupSourceHash);
        if (ReplayComparison.Difference(ReplayComparison.Element(setup.InitialState),
            ReplayComparison.Element(state), "initialState") is { } statePath)
            throw new ScenarioFault("INVALID_INPUT", statePath);
        if (degraded is not null && ReplayComparison.Difference(ReplayComparison.Element(setup.Degraded),
            ReplayComparison.Element(degraded), "manifest.degraded") is { } degradedPath)
            throw new ScenarioFault("INVALID_INPUT", degradedPath);
        return new(setup, rules);
    }

    private static CombatReplaySession Admit(StaticData data, ScenarioInput input, ScenarioBuilder builder,
        string? hash, CombatRuleSet rules)
    {
        try { return new(ScenarioAdmission.Compile(data, rules, input, builder.State, hash), rules, true); }
        catch (ScenarioFault fault) { builder.Locate(fault); throw; }
    }

    public ApplyResult Apply(string opId, long expectedRevision, string owner, IReadOnlyList<ReplayCommand> commands)
    {
        lock (gate)
        {
            if (Begin<ApplyResult>(opId, expectedRevision) is { } old) return old;
            if (!input.Teams.Any(t => t.Id == owner)) return Fail<ApplyResult>(opId, "INVALID_INPUT", "owner");
            var reservations = new List<(string Owner, ReplayCommand Command, long Reserved)>();
            long delta = 0;
            foreach (var command in commands)
            {
                var size = ReplayJson.Size(new RecordedCommand(long.MaxValue, owner, "manual", int.MaxValue, command));
                delta += size;
                reservations.Add((owner, command, size)); // ReplayCommand contains immutable scalar fields.
            }
            if (delta + recordBytes >= RuleSet.RecordBudgetBytes)
                return Fail<ApplyResult>(opId, "RECORD_BUDGET_EXHAUSTED", "apply",
                    new { recordBytes, recordBudgetBytes = RuleSet.RecordBudgetBytes, requiredBytes = delta });
            pending.AddRange(reservations);
            recordBytes += delta;
            return Cache(opId, new ApplyResult(opId, ++revision, true, frames.Count, []));
        }
    }

    public StepResult Step(string opId, long expectedRevision, int ticks = 1, int budgetMs = 2000)
        => StepOnWorker(opId, expectedRevision, ticks, budgetMs, CancellationToken.None);

    internal StepResult StepOnWorker(string opId, long expectedRevision, int ticks, int budgetMs,
        CancellationToken cancellationToken)
    {
        int from;
        long acceptedRevision;
        lock (gate)
        {
            if (Begin<StepResult>(opId, expectedRevision) is { } old) return old;
            if (ticks is < 1 or > 3600 || budgetMs <= 0) return Fail<StepResult>(opId, "INVALID_INPUT", "step");
            busy = true; Volatile.Write(ref canceled, 0);
            from = frames.Count; acceptedRevision = ++revision;
        }
        var clock = Stopwatch.StartNew();
        var stop = (string?)null;
        var activeReplacements = Array.Empty<KeyValuePair<string, ScenarioScript>>();
        var activatedReplacements = 0;
        // Benchmarks already defer the same owner facts until after their measured window.
        List<(int Tick, ScenarioScriptDiagnostic[] Owners)>? diagnosticTicks =
            BenchmarkDiagnostics.Enabled && MeasureTick is null ? [] : null;
        try
        {
            for (var i = 0; i < ticks && Tick < input.DurationSeconds; i++)
            {
                var tick = Tick + 1;
                var commands = new List<RecordedCommand>();
                PendingReplacement[] replacements;
                lock (gate)
                {
                    replacements = pendingReplacements.ToArray();
                    pendingReplacements.Clear();
                    activeReplacements = pendingScripts.ToArray();
                    pendingScripts.Clear();
                }
                activatedReplacements = 0;
                foreach (var replacement in activeReplacements)
                {
                    scripts.Activate(replacement.Key, replacement.Value);
                    activatedReplacements++;
                }
                var scriptStart = MeasureTick is null ? 0 : Stopwatch.GetTimestamp();
                var scripted = scripts.Run();
                diagnosticTicks?.Add((tick, scripts.LastDiagnostics));
                var scriptMs = MeasureTick is null ? 0 : Stopwatch.GetElapsedTime(scriptStart).TotalMilliseconds;
                var scheduled = input.Commands?.Where(c => c.Tick == tick) ?? [];
                // Same-owner input retains its input order; manual commands follow it.
                foreach (var owner in input.Teams.Select(t => t.Id).Order(StringComparer.Ordinal))
                {
                    foreach (var command in scripted.Commands.GetValueOrDefault(owner) ?? [])
                        commands.Add(new(commandSequence++, owner, "script", commands.Count, command));
                    foreach (var command in scheduled.Where(c => c.Owner == owner))
                        commands.Add(new(commandSequence++, owner, "input", commands.Count, command.Command));
                    foreach (var command in pending.Where(c => c.Owner == owner))
                        commands.Add(new(commandSequence++, owner, "manual", commands.Count, command.Command));
                }
                foreach (var command in commands) runtime.Submit(command);
                var kernelStart = MeasureTick is null ? 0 : Stopwatch.GetTimestamp();
                runtime.World.AdvanceTo(tick * CombatRuleSet.TickUs);
                var kernelMs = MeasureTick is null ? 0 : Stopwatch.GetElapsedTime(kernelStart).TotalMilliseconds;
                var outcomes = runtime.DrainCommands();
                var frame = projection.Frame(tick, runtime.Kernel.DrainEvents(), commands, outcomes.Rejections);
                var replaced = replacements.Select(r => new ScriptReplacement(r.Owner, r.BundleHash)).ToArray();
                var record = new TickRecord(tick, Array.AsReadOnly(commands.ToArray()), scripted.Records, replaced);
                lock (gate)
                {
                    foreach (var command in pending) recordBytes -= command.Reserved;
                    pending.Clear();
                    foreach (var replacement in replacements) recordBytes -= replacement.Reserved;
                    pendingReplacements.Clear();
                    recordBytes += ReplayJson.Size(new { type = "tick", tick, frame, record });
                    if (tick % 300 == 0)
                        recordBytes += ReplayJson.Size(scripts.Checkpoint(tick));
                    observedMemory = input.Teams.ToDictionary(t => t.Id, t => scripts.Memory(t.Id),
                        StringComparer.Ordinal);
                    var observationStart = MeasureTick is null ? 0 : Stopwatch.GetTimestamp();
                    scripts.Publish(frame);
                    if (MeasureTick is not null)
                        scriptMs += Stopwatch.GetElapsedTime(observationStart).TotalMilliseconds;
                    frames.Add(frame); records.Add(record);
                    exhausted = recordBytes >= RuleSet.RecordBudgetBytes;
                }
                MeasureTick?.Invoke(scriptMs, kernelMs);
                if (exhausted) { stop = "RECORD_BUDGET"; break; }
                if (Volatile.Read(ref canceled) != 0 || cancellationToken.IsCancellationRequested)
                { stop = "CANCELED"; break; }
                if (clock.ElapsedMilliseconds >= budgetMs) { stop = "BUDGET"; break; }
            }
            lock (gate)
            {
                var result = new StepResult(opId, acceptedRevision, frames.Count - 1,
                    stop is null, frames.Skip(from).ToList().AsReadOnly(),
                    records.Skip(from).Select(r => r!).ToList().AsReadOnly(), recordBytes,
                    RuleSet.RecordBudgetBytes, stop);
                return Cache(opId, result);
            }
        }
        catch
        {
            // An unexpected engine fault may leave an incomplete boundary: never step this world again.
            for (var i = activatedReplacements; i < activeReplacements.Length; i++)
                activeReplacements[i].Value.Dispose();
            lock (gate) faulted = true;
            throw;
        }
        finally
        {
            lock (gate)
            {
                busy = false;
                if (closing) FinishClose();
            }
            if (diagnosticTicks is not null)
                foreach (var trace in diagnosticTicks)
                    BenchmarkDiagnostics.ScenarioOwners(SessionId, opId, trace.Tick, trace.Owners);
        }
    }

    public void Cancel() => Volatile.Write(ref canceled, 1);

    // The verifier owns this fresh session and supplies only recorded commands; no input scheduling.
    internal ReplayFrame ReplayRecordedTick(int tick, IReadOnlyList<RecordedCommand> commands)
    {
        foreach (var command in commands) runtime.Submit(command);
        runtime.World.AdvanceTo(tick * CombatRuleSet.TickUs);
        var outcomes = runtime.DrainCommands();
        return projection.Frame(tick, runtime.Kernel.DrainEvents(), outcomes.Commands, outcomes.Rejections);
    }

    public object Observe(string owner)
    {
        lock (gate)
        {
            RequireOpen();
            if (!input.Teams.Any(t => t.Id == owner)) throw new ScenarioFault("INVALID_INPUT", "owner");
            var frame = frames[^1];
            var observation = scripts.Observation(owner);
            return new { owner, tick = frame.Tick, revision, observation,
                memory = observedMemory.GetValueOrDefault(owner, "{}"),
                entities = observation.Ships.Where(e => (string)e["owner"]! == owner).ToArray(),
                unsupported = Array.Empty<string>() };
        }
    }

    public object Export(string path)
    {
        var range = Frames(0, Tick);
        using (var file = File.Create(path))
        using (var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionLevel.Optimal))
        {
            void Write(object value)
            {
                gzip.Write(ReplayJson.Bytes(value));
                gzip.WriteByte((byte)'\n');
            }
            Write(ReplayHeader);
            for (var tick = 0; tick < range.Frames.Count; tick++)
            {
                Write(new { type = "tick", tick, frame = range.Frames[tick], record = range.Records[tick] });
                if (tick > 0 && tick % 300 == 0) Write(scripts.Checkpoint(tick));
            }
            Write(new { type = "footer", ticks = range.Frames.Count - 1, finalHash = range.Frames[^1].Hash,
                completed = range.Frames.Count - 1 == input.DurationSeconds });
        }
        return new { bytes = new FileInfo(path).Length, ticks = range.Frames.Count - 1,
            finalHash = range.Frames[^1].Hash };
    }

    public FrameRange Frames(int fromTick, int toTick)
    {
        lock (gate)
        {
            RequireOpen();
            if (fromTick < 0 || toTick < fromTick || toTick >= frames.Count)
                throw new ScenarioFault("INVALID_INPUT", "tickRange");
            return new(frames.GetRange(fromTick, toTick - fromTick + 1).AsReadOnly(),
                records.GetRange(fromTick, toTick - fromTick + 1).AsReadOnly());
        }
    }

    private JsonElement Header(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> table)
        => JsonSerializer.SerializeToElement(new { type = "header", manifest = Manifest,
            ruleSet = RuleSet.Package, input = OriginalInput, initialState = InitialState,
            bundles = table }, Fitting.FitEvalContract.Json);

    public Task CloseAsync()
    {
        lock (gate)
        {
            closing = true; Cancel();
            if (!busy) FinishClose();
            return closed.Task;
        }
    }

    private void FinishClose()
    {
        foreach (var script in pendingScripts.Values) script.Dispose();
        pendingScripts.Clear();
        pendingReplacements.Clear();
        if (!scriptsDisposed) { scripts.Dispose(); scriptsDisposed = true; }
        closed.TrySetResult();
    }

    private T? Begin<T>(string opId, long expectedRevision) where T : class
    {
        RequireOpen();
        if (busy) throw new ScenarioFault("SESSION_BUSY", "session");
        if (operations.TryGetValue(opId, out var cached))
            return cached is ScenarioFault fault ? throw fault : cached is T typed ? typed
                : throw new ScenarioFault("INVALID_INPUT", "opId");
        if (expectedRevision != revision)
            return Fail<T>(opId, "REVISION_MISMATCH", "expectedRevision", new { revision, tick = frames.Count - 1 });
        if (exhausted) return Fail<T>(opId, "RECORD_BUDGET_EXHAUSTED", "session",
            new { recordBytes, recordBudgetBytes = RuleSet.RecordBudgetBytes, requiredBytes = 0 });
        return null;
    }

    private void RequireOpen()
    {
        if (closing) throw new ScenarioFault(closed.Task.IsCompleted ? "SESSION_NOT_FOUND" : "SESSION_CLOSING",
            "session");
        if (faulted) throw new ScenarioFault("SESSION_FAULTED", "session");
    }
    private T Fail<T>(string opId, string code, string path, object? details = null)
    {
        var fault = new ScenarioFault(code, path, details);
        Cache(opId, fault);
        throw fault;
    }
    private T Cache<T>(string opId, T result) where T : class
    {
        operations.Add(opId, result);
        operationOrder.Enqueue(opId);
        if (operationOrder.Count > 64) operations.Remove(operationOrder.Dequeue());
        return result;
    }
}
