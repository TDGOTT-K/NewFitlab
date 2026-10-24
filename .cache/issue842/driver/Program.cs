using System.Diagnostics;
using System.Runtime;
using System.Text.Json;
using NEngine.Engine.Tests;

OwnProvenance.Register();
Console.WriteLine(JsonSerializer.Serialize(new
{
    kind = "startup", process = Environment.ProcessId, runtime = Environment.Version.ToString(),
    serverGc = GCSettings.IsServerGC, gcLatency = GCSettings.LatencyMode.ToString(),
    qpcFrequency = Stopwatch.Frequency,
    gcConcurrentEnvironment = Environment.GetEnvironmentVariable("DOTNET_gcConcurrent"),
    gcConfiguration = GC.GetConfigurationVariables()
}));
await new ScenarioScriptTests().Source_admission_preserves_owner_limit_and_ship_names_atomically(10, false, false);
Console.WriteLine("original_initial10_direct_unforced=PASS");
