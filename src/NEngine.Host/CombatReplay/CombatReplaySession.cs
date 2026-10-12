using System.Diagnostics;
using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

/// <summary>Single-writer in-memory combat core. Transport scheduling and replay files belong above it.</summary>
public sealed class CombatReplaySession
{
    private readonly object gate = new();
    private readonly ReplayWorld runtime;
    private readonly ReplayProjection projection;
    private readonly List<ReplayFrame> frames = [];
    private readonly List<TickRecord?> records = [];
    private readonly Dictionary<string, object> operations = new(StringComparer.Ordinal);
    private readonly Queue<string> operationOrder = new();
    private readonly List<(string Owner, ReplayCommand Command, long Reserved)> pending = [];
    private readonly ScenarioInput input;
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

    private CombatReplaySession(ScenarioSetup setup, CombatRuleSet rules)
    {
        input = setup.Input; RuleSet = rules;
        OriginalInput = JsonSerializer.SerializeToElement(input, Fitting.FitEvalContract.Json);
        runtime = new(setup); projection = new(runtime, setup, rules);
        runtime.World.AdvanceTo(0);
        var frame = projection.Frame(0, runtime.Kernel.DrainEvents(), [], []);
        var header = new { type = "header", manifest = Manifest, ruleSet = rules.Package,
            input = OriginalInput, bundles = new Dictionary<string, object>() };
        // Reserve the maximum footer for v1's bounded duration; preserve this reserve until close/export.
        recordBytes = ReplayJson.Size(header)
            + ReplayJson.Size(new { type = "tick", tick = 0, frame, record = (object?)null })
            + ReplayJson.Size(new { type = "footer", ticks = 3600,
                finalHash = new string('f', 64), completed = false });
        if (recordBytes >= rules.RecordBudgetBytes)
            throw new ScenarioFault("RECORD_BUDGET_EXHAUSTED", "open",
                new { recordBytes, recordBudgetBytes = rules.RecordBudgetBytes });
        frames.Add(frame); records.Add(null);
    }

    public static CombatReplaySession Open(StaticData data, ScenarioInput input, CombatRuleSet? rules = null)
    {
        rules ??= new(data);
        rules.RequireData(data);
        // Own the input once at the cold boundary; later caller mutations cannot change the fixed package/header.
        var owned = JsonSerializer.Deserialize<ScenarioInput>(ReplayJson.Bytes(input),
            Fitting.FitEvalContract.Json)!;
        return new(ScenarioAdmission.Compile(data, rules, owned), rules);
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

    internal ApplyResult ApplySource(string opId, long expectedRevision)
    {
        lock (gate)
        {
            if (Begin<ApplyResult>(opId, expectedRevision) is { } old) return old;
            return Fail<ApplyResult>(opId, "UNSUPPORTED_MECHANISM", "source");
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
        try
        {
            for (var i = 0; i < ticks && Tick < input.DurationSeconds; i++)
            {
                var tick = Tick + 1;
                var commands = new List<RecordedCommand>();
                var scheduled = input.Commands?.Where(c => c.Tick == tick) ?? [];
                // Same-owner input retains its input order; manual commands follow it.
                foreach (var owner in input.Teams.Select(t => t.Id).Order(StringComparer.Ordinal))
                {
                    foreach (var command in scheduled.Where(c => c.Owner == owner))
                        commands.Add(new(commandSequence++, owner, "input", commands.Count, command.Command));
                    foreach (var command in pending.Where(c => c.Owner == owner))
                        commands.Add(new(commandSequence++, owner, "manual", commands.Count, command.Command));
                }
                foreach (var command in commands) runtime.Submit(command);
                runtime.World.AdvanceTo(tick * CombatRuleSet.TickUs);
                var outcomes = runtime.DrainCommands();
                var frame = projection.Frame(tick, runtime.Kernel.DrainEvents(), commands, outcomes.Rejections);
                var record = new TickRecord(tick, Array.AsReadOnly(commands.ToArray()), [], []);
                lock (gate)
                {
                    foreach (var command in pending) recordBytes -= command.Reserved;
                    pending.Clear();
                    recordBytes += ReplayJson.Size(new { type = "tick", tick, frame, record });
                    if (tick % 300 == 0)
                        recordBytes += ReplayJson.Size(new { type = "checkpoint", tick, memory = new { } });
                    frames.Add(frame); records.Add(record);
                    exhausted = recordBytes >= RuleSet.RecordBudgetBytes;
                }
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
            lock (gate) faulted = true;
            throw;
        }
        finally
        {
            lock (gate)
            {
                busy = false;
                if (closing) closed.TrySetResult();
            }
        }
    }

    public void Cancel() => Volatile.Write(ref canceled, 1);

    public object Observe(string owner)
    {
        lock (gate)
        {
            RequireOpen();
            if (!input.Teams.Any(t => t.Id == owner)) throw new ScenarioFault("INVALID_INPUT", "owner");
            var frame = frames[^1];
            var ids = input.Ships.Where(s => s.Team == owner).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
            return new { owner, tick = frame.Tick, revision, observation = (object?)null, memory = (string?)null,
                entities = frame.Entities.Where(e => ids.Contains(e.Id)).ToArray(),
                unsupported = new[] { "scripts.observation", "scripts.memory" } };
        }
    }

    internal object Export(string path)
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
            Write(new { type = "header", manifest = Manifest, ruleSet = RuleSet.Package,
                input = OriginalInput, bundles = new Dictionary<string, object>() });
            for (var tick = 0; tick < range.Frames.Count; tick++)
            {
                Write(new { type = "tick", tick, frame = range.Frames[tick], record = range.Records[tick] });
                if (tick > 0 && tick % 300 == 0) Write(new { type = "checkpoint", tick, memory = new { } });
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

    public Task CloseAsync()
    {
        lock (gate)
        {
            closing = true; Cancel();
            if (!busy) closed.TrySetResult();
            return closed.Task;
        }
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
