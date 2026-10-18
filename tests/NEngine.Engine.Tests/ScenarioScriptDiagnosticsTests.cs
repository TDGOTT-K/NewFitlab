using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Scripting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ScenarioScriptDiagnosticsTests
{
    // Synthetic raw records test retention; they do not reconstruct any historical failed run.
    [Fact]
    public void DeferredSideChannelKeepsRawDeadlineInterruptAndResourceOutcomesSeparate()
    {
        var directory = Directory.CreateTempSubdirectory("script-diagnostic-");
        try
        {
            var deadline = new ScriptTick(25, 20, true, null, null) { WatchdogExpired = true,
                WatchdogLimitMs = 20, Execution = new(100, 125, 120, 124, 0, 1, false, null, null, null, null) };
            var interrupted = deadline with { Error = "interrupted", WatchdogInterruptMs = 21,
                Execution = new(100, 125, 120, 124, 121, 1, true, "ScriptInterruptedException", null, 122, "invoke") };
            var resource = deadline with { Error = "stack limit", WatchdogExpired = false,
                Execution = new(100, 110, 120, 109, 0, 1, true, "ScriptEngineException", false, 108, "serialize") };
            var path = Path.Combine(directory.FullName, "scenario-script-session-operation.json");
            using (var trace = new ScenarioScriptDiagnostics(directory.FullName, "session", "operation"))
            {
                trace.Capture(1, ["owner0", "owner8", "owner9"], [deadline, interrupted, resource]);
                Assert.False(File.Exists(path));
                trace.Capture(2, ["owner0"], [new(1, 1, false, "{}", null)]);
            }
            var report = JsonNode.Parse(File.ReadAllText(path))!;
            var ticks = report["ticks"]!.AsArray(); Assert.Equal(2, ticks.Count);
            var owners = ticks[0]!["owners"]!.AsArray(); Assert.Equal(3, owners.Count);
            Assert.Null(owners[0]!["Error"]);
            Assert.Equal(0, owners[0]!["Execution"]!["InterruptedAt"]!.GetValue<long>());
            Assert.Equal(120, owners[0]!["Execution"]!["DeadlineAt"]!.GetValue<long>());
            Assert.Equal(124, owners[0]!["Execution"]!["CheckedAt"]!.GetValue<long>());
            Assert.Equal(121, owners[1]!["Execution"]!["InterruptedAt"]!.GetValue<long>());
            Assert.False(owners[2]!["WatchdogExpired"]!.GetValue<bool>());
            Assert.True(owners[2]!["Execution"]!["ResourceLimited"]!.GetValue<bool>());
            Assert.Equal("serialize", owners[2]!["Execution"]!["ExceptionPhase"]!.GetValue<string>());
            Assert.Equal("owner9", owners[2]!["owner"]!.GetValue<string>());
            Assert.False(ticks[1]!["owners"]![0]!["Limited"]!.GetValue<bool>());
            Assert.Null(ScenarioScriptDiagnostics.Create("s", "o", benchmark: true));
            using var unavailable = new ScenarioScriptDiagnostics(path, "s", "o");
            unavailable.Capture(3, ["owner0"], [deadline]); // File-as-directory failure must not throw.
        }
        finally { directory.Delete(true); }
    }
}
