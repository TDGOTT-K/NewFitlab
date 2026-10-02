using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace NEngine.Integration.Tests.OraclePatch;

[CollectionDefinition("OraclePatch", DisableParallelization = true)]
public sealed class OraclePatchCollection : ICollectionFixture<OraclePatchFixture> { }

public sealed class OraclePatchFixture : IDisposable
{
    private readonly AssemblyLoadContext rawContext = new("T105-raw", isCollectible: true);
    private readonly AssemblyLoadContext patchedContext = new("T105-patched", isCollectible: true);
    public string Root { get; }
    public string RawDirectory => Path.Combine(Root, "oracle", "raw");
    public string PatchedDirectory => Path.Combine(Root, "oracle", "patched");
    public Assembly Raw { get; }
    public Assembly Patched { get; }
    public JsonDocument RawManifest { get; }
    public JsonDocument PatchedManifest { get; }
    public string OriginalManifestHash { get; }
    public string PatchedManifestHash { get; }

    public OraclePatchFixture()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "AGENTS.md"))) directory = directory.Parent!;
        Root = directory.FullName;
        Assert.True(File.Exists(Path.Combine(RawDirectory, "ORACLE.json")), "Prebuild the raw oracle first.");
        RequireSuccess(Run("tools/oracle-patch.ps1", "-Action", "check", "-RequireOutputs"));
        OriginalManifestHash = Hash(Path.Combine(RawDirectory, "ORACLE.json"));
        RawManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(RawDirectory, "ORACLE.json")));
        PatchedManifestHash = Hash(Path.Combine(PatchedDirectory, "ORACLE.json"));
        PatchedManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(PatchedDirectory, "ORACLE.json")));
        Raw = rawContext.LoadFromAssemblyPath(Path.Combine(RawDirectory, "bin", "NEngine.Core.dll"));
        Patched = patchedContext.LoadFromAssemblyPath(Path.Combine(PatchedDirectory, "bin", "NEngine.Core.dll"));
    }

    public Func<double, double> Unary(string name) => Patched.GetType("NEngine.Kernel.Determinism.DetMath")!
        .GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
        .CreateDelegate<Func<double, double>>();

    public Func<double, double, double> Binary(string name) =>
        Patched.GetType("NEngine.Kernel.Determinism.DetMath")!
            .GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate<Func<double, double, double>>();

    public static Func<int, double> Penalty(Assembly assembly) => assembly.GetType("NEngine.Core.AttributeEvaluator")!
        .GetMethod("StackingPenalty")!.CreateDelegate<Func<int, double>>();

    public (int ExitCode, string Output) Run(string script, params string[] arguments)
    {
        var info = new ProcessStartInfo("pwsh")
        {
            WorkingDirectory = Root, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
        };
        foreach (var argument in new[] { "-NoProfile", "-File", Path.Combine(Root, script) }.Concat(arguments))
            info.ArgumentList.Add(argument);
        info.Environment.TryGetValue("GIT_CONFIG_COUNT", out var configCount);
        var count = int.Parse(configCount ?? "0");
        info.Environment["GIT_CONFIG_KEY_" + count] = "safe.directory";
        info.Environment.TryGetValue("NENGINE_ORACLE_SOURCE", out var source);
        info.Environment["GIT_CONFIG_VALUE_" + count] = source ?? "D:/AI/GPT6/N号引擎-维护-0.201-r45";
        info.Environment["GIT_CONFIG_COUNT"] = (count + 1).ToString();
        info.Environment["UseSharedCompilation"] = "false";
        using var process = Process.Start(info)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        var finished = process.WaitForExit(60_000);
        if (!finished) process.Kill(entireProcessTree: true);
        Assert.True(finished, "T105 child process exceeded 60 seconds: " + script);
        var output = stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult();
        File.AppendAllText(Path.Combine(Root, ".tools", "T105-processes.log"),
            script + " " + string.Join(' ', arguments) + "\n" + output + "\n");
        return (process.ExitCode, output);
    }

    public void AssertRawUnchanged()
    {
        Assert.Equal(OriginalManifestHash, Hash(Path.Combine(RawDirectory, "ORACLE.json")));
        AssertArtifact(RawDirectory, RawManifest, raw: true);
    }

    public void AssertPatchedUnchanged()
    {
        Assert.Equal(PatchedManifestHash, Hash(Path.Combine(PatchedDirectory, "ORACLE.json")));
        AssertArtifact(PatchedDirectory, PatchedManifest, raw: false);
    }

    private static void AssertArtifact(string directory, JsonDocument manifest, bool raw)
    {
        foreach (var group in new[] { "source_files", "outputs" })
        {
            var entries = manifest.RootElement.GetProperty(group).EnumerateObject().ToArray();
            var subtree = group == "source_files" ? "src" : "bin";
            var actual = Directory.GetFiles(Path.Combine(directory, subtree), "*", SearchOption.AllDirectories)
                .Select(p => Path.GetRelativePath(directory, p).Replace('\\', '/'));
            if (group == "source_files")
                actual = actual.Where(p => !p.Split('/').Skip(1).Any(part => part is "bin" or "obj"));
            else if (raw) actual = actual.Append("export.tar");
            Assert.Equal(entries.Select(e => e.Name).Order(StringComparer.Ordinal),
                actual.Order(StringComparer.Ordinal));
            foreach (var entry in entries)
                Assert.Equal(entry.Value.GetString(), Hash(Path.Combine(directory, entry.Name)));
        }
    }

    public static void RequireSuccess((int ExitCode, string Output) result) =>
        Assert.True(result.ExitCode == 0, result.Output);

    public static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))
        .ToLowerInvariant();

    public static void Bits(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToUInt64Bits(expected), BitConverter.DoubleToUInt64Bits(actual));

    public static void Ulp(double expected, double actual, string input)
    {
        Assert.True(double.IsFinite(actual), input + " produced nonfinite result");
        static ulong Ordered(double value)
        {
            var bits = BitConverter.DoubleToUInt64Bits(value);
            return (bits >> 63) == 0 ? bits | 0x8000000000000000UL : ~bits;
        }
        var a = Ordered(expected);
        var b = Ordered(actual);
        var distance = a >= b ? a - b : b - a;
        Assert.True(distance <= 1,
            $"{input}: expected={BitConverter.DoubleToUInt64Bits(expected):X16} " +
            $"actual={BitConverter.DoubleToUInt64Bits(actual):X16} ULP={distance}");
    }

    public void Dispose()
    {
        AssertRawUnchanged();
        AssertPatchedUnchanged();
        RawManifest.Dispose();
        PatchedManifest.Dispose();
        rawContext.Unload();
        patchedContext.Unload();
    }
}
