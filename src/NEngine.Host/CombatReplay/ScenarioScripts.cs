using System.Text;
using System.Text.Json;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

/// <summary>Cold script boundary: immutable snapshots in, recorded intents and Memory out.</summary>
internal sealed class ScenarioScripts(ScenarioInput input, ReplayManifest manifest, ReplayWorld world,
    ReplayProjection projection) : IDisposable
{
    internal const int SupportedOwnerLimit = 10;
    private readonly Dictionary<string, ScenarioScript> owners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> memory = new(StringComparer.Ordinal);
    private readonly SortedDictionary<int, IReadOnlyDictionary<string, string>> checkpoints = [];
    private Dictionary<string, object> observations = new(StringComparer.Ordinal);
    private double speed;
    private bool calibrated;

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

    internal object Observation(string owner) => observations[owner];

    // Called by the single writer while publishing a completed frame under the session gate.
    // Observe may run during the next tick; it must never combine an old frame with live module rows.
    internal void Capture(ReplayFrame frame) => observations = input.Teams.ToDictionary(
        team => team.Id, team => BuildObservation(team.Id, frame), StringComparer.Ordinal);

    private object BuildObservation(string owner, ReplayFrame frame)
    {
        // The single-system combat rules expose all in-space hulls; Game.ships contains only controlled hulls.
        var visible = world.Visible(owner).ToHashSet(StringComparer.Ordinal);
        var ships = frame.Entities.Where(e => visible.Contains(e.Id))
            .Select((e, index) =>
            {
                var info = manifest.Entities.Single(i => i.Id == e.Id);
                return new { e.Id, info.Name, owner = info.Team, index, e.State,
                    info.TypeId, info.GroupId, info.Radius,
                    pos = new { x = e.Pos[0], y = e.Pos[1], z = e.Pos[2] },
                    vel = new { x = e.Vel[0], y = e.Vel[1], z = e.Vel[2] }, e.Hp, e.Cap,
                    heading = new { x = e.Heading[0], y = e.Heading[1], z = e.Heading[2] }, e.Heat,
                    attributes = info.Base.ToDictionary(p => p.Key, p => e.Cur.GetValueOrDefault(p.Key, p.Value)),
                    effects = frame.ActiveEffects.Where(effect => effect.SourceId == e.Id
                        || effect.TargetId == e.Id).ToArray(),
                    maneuver = e.Nav is null ? null : new { type = e.Nav.Mode, action = e.Nav.Mode,
                        target = e.Nav.TargetId, range = e.Nav.Distance },
                    locks = e.Locks.Where(l => l.State == "locked").Select(l => l.TargetId).ToArray(),
                    locking = e.Locks.Where(l => l.State == "locking").Select(l => l.TargetId).ToArray(),
                    lockDetails = e.Locks,
                    modules = e.Modules.Select(m => world.ScriptModule(e.Id, m)).ToArray(),
                    drones = world.ScriptDrones(e.Id, projection) };
            }).ToArray();
        return new { time = frame.Tick, owner, ships };
    }

    internal (IReadOnlyList<object> Records, IReadOnlyDictionary<string, IReadOnlyList<ReplayCommand>> Commands)
        Run(ReplayFrame frame)
    {
        var records = new List<object>();
        var commands = new Dictionary<string, IReadOnlyList<ReplayCommand>>(StringComparer.Ordinal);
        var ordered = owners.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
        var observations = ordered.Select(pair =>
            Encoding.UTF8.GetString(ReplayJson.Bytes(Observation(pair.Key)))).ToArray();
        var results = new ScriptTick[ordered.Length];
        Parallel.For(0, ordered.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 },
            i => results[i] = ordered[i].Value.Tick(observations[i]));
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
                    .Deserialize<ReplayCommand[]>(Fitting.FitEvalContract.Json)!;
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
        return (records.AsReadOnly(), commands);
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
        speed = CpuCalibration.ReferenceMs / CpuCalibration.Measure();
        calibrated = true;
    }

    private ScenarioScript NewScript(string owner, IReadOnlyDictionary<string, string> bundle)
    {
        var seed = System.Security.Cryptography.SHA256.HashData(ReplayJson.Bytes(new { input.Seed, owner }));
        return new(Encoding.UTF8.GetString(ReplayJson.Bytes(bundle)),
            System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(seed), speed);
    }

    public void Dispose() { foreach (var owner in owners.Values) owner.Dispose(); }
}
