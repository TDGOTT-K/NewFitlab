using System.Diagnostics;
using System.Runtime;
using System.Security.Cryptography;
using System.Text.Json;

// Temporary #840: only this process's loaded modules, after work or an unhandled failure, never inside Step.
internal static class OwnProvenance
{
    private static int captured;

    internal static void Register()
    {
        if (Environment.GetEnvironmentVariable("NENGINE_CYCLE_PROVENANCE_DIR") is not { } directory) return;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Capture(directory, "exit");
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Capture(directory, "unhandled");
    }

    private static void Capture(string directory, string reason)
    {
        if (Interlocked.Exchange(ref captured, 1) != 0) return;
        using var process = Process.GetCurrentProcess();
        var modules = process.Modules.Cast<ProcessModule>().Select(m => Identity(m.FileName)).ToArray();
        var assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic)
            .Select(a => new { name = a.FullName, mvid = a.ManifestModule.ModuleVersionId,
                file = a.Location.Length == 0 ? null : Identity(a.Location) }).ToArray();
        var payload = new
        {
            process = Environment.ProcessId, reason, arguments = Environment.GetCommandLineArgs(),
            runtime = Environment.Version.ToString(), runtimeDirectory = typeof(object).Assembly.Location,
            serverGc = GCSettings.IsServerGC, gcLatency = GCSettings.LatencyMode.ToString(),
            gcConfiguration = GC.GetConfigurationVariables(), modules, assemblies
        };
        using var output = new FileStream(Path.Combine(directory, $"{Environment.ProcessId}.{reason}.json"),
            FileMode.CreateNew);
        JsonSerializer.Serialize(output, payload);
    }

    private static object Identity(string path)
    {
        using var input = File.OpenRead(path);
        return new { path, bytes = input.Length, sha256 = Convert.ToHexStringLower(SHA256.HashData(input)) };
    }
}
