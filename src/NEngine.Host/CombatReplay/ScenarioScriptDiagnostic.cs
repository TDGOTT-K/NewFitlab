using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

// Opt-in observer data only: never included in frames, recordings, hashes or RPC results.
internal sealed record ScenarioScriptDiagnostic(string Owner, ScriptTick Runtime,
    double CalibrationMs, string? Fault, IReadOnlyList<string> Logs);
