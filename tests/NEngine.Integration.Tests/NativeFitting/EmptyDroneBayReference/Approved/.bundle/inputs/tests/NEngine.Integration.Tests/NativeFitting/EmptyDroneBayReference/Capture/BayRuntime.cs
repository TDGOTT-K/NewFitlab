using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NEngine.Core.Dogma;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal sealed class BayRuntime : IDisposable
{
    private readonly string root;
    private readonly JsonObject identity;
    private readonly string frameworkDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
    internal List<object> Loads { get; } = [];

    internal BayRuntime(string root, JsonObject identity)
    {
        this.root = root; this.identity = identity;
        AppDomain.CurrentDomain.AssemblyLoad += Loaded;
        foreach (var entry in identity["runtime"]!.AsArray())
        {
            var slot = entry!["slot"]!.GetValue<string>();
            if (slot.EndsWith(".dll", StringComparison.Ordinal) && slot != "raw-oracle.dll")
                Assembly.Load(AssemblyName.GetAssemblyName(Path.Combine(root, entry["path"]!.GetValue<string>())));
        }
        // Load the declared third-party runtime closure before the first identity snapshot.
        foreach (var entry in identity["inputs"]!.AsArray())
            if (entry!["role"]!.GetValue<string>() == "capture"
                && entry["path"]!.GetValue<string>().Contains("/bin/Release/net10.0/", StringComparison.Ordinal)
                && entry["path"]!.GetValue<string>().EndsWith(".dll", StringComparison.Ordinal))
                Assembly.Load(AssemblyName.GetAssemblyName(Path.Combine(root, entry["path"]!.GetValue<string>())));
        _ = typeof(Assert).Assembly;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) Validate(assembly);
    }

    internal static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    internal static void CheckInputs(string root, string planPath, JsonObject identity)
    {
        var plan = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root, planPath)))!.AsObject();
        var entries = new SortedDictionary<string, string>(StringComparer.Ordinal) { [planPath] = "plan" };
        Assert.Equal(new[] { "auxiliary", "capture", "input", "lock", "oracle", "schema" },
            plan["dependencies"]!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
        foreach (var (role, selectors) in plan["dependencies"]!.AsObject())
            foreach (var selector in selectors!.AsArray())
            {
                var name = selector!["path"]!.GetValue<string>();
                var paths = selector["kind"]!.GetValue<string>() == "tree"
                    ? Directory.GetFiles(Path.Combine(root, name), "*", SearchOption.AllDirectories)
                        .Select(p => Path.GetRelativePath(root, p).Replace('\\', '/')) : [name];
                foreach (var path in paths) entries.Add(path, role);
            }
        var actual = new JsonArray(entries.Select(p => (JsonNode?)Entry(root, p.Key, "role", p.Value)).ToArray());
        BayJson.Equal(identity["inputs"], actual, "complete-input-identity");
        var runtime = new JsonArray(plan["runtime"]!.AsObject().OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => (JsonNode?)Entry(root, p.Value!.GetValue<string>(), "slot", p.Key)).ToArray());
        BayJson.Equal(identity["runtime"], runtime, "complete-binary-identity");
    }

    private static JsonObject Entry(string root, string path, string field, string value)
        => new() { ["path"] = path, ["bytes"] = new FileInfo(Path.Combine(root, path)).Length,
            ["sha256"] = Hash(Path.Combine(root, path)), [field] = value };

    internal object Verify(string output)
    {
        var pairs = new List<object>();
        foreach (var (slot, assembly) in new[]
        {
            ("capture", Assembly.GetExecutingAssembly()), ("loaded-oracle", typeof(EveFitting).Assembly),
            ("admission", Assembly.Load("NEngine.Admission")), ("kernel", Assembly.Load("NEngine.Kernel")),
            ("dogma", Assembly.Load("NEngine.Dogma")), ("rules-eve", Assembly.Load("NEngine.Rules.Eve")),
        })
        {
            var expected = identity["runtime"]!.AsArray().Single(e => e!["slot"]!.GetValue<string>() == slot + ".dll")!;
            Assert.Equal(Path.GetFullPath(Path.Combine(root, expected["path"]!.GetValue<string>())),
                Path.GetFullPath(assembly.Location), ignoreCase: true);
            pairs.Add(BayPdb.Proof(root, assembly.Location, slot, identity, output));
        }
        var raw = identity["runtime"]!.AsArray().Single(e => e!["slot"]!.GetValue<string>() == "raw-oracle.dll")!;
        foreach (var extension in new[] { ".dll", ".pdb" })
            Assert.Equal(identity["runtime"]!.AsArray().Single(e =>
                    e!["slot"]!.GetValue<string>() == "raw-oracle" + extension)!["sha256"]!.GetValue<string>(),
                identity["runtime"]!.AsArray().Single(e =>
                    e!["slot"]!.GetValue<string>() == "loaded-oracle" + extension)!["sha256"]!.GetValue<string>());
        pairs.Add(BayPdb.Proof(root, Path.Combine(root, raw["path"]!.GetValue<string>()),
            "raw-oracle", identity, output));
        Validate(typeof(Assert).Assembly);
        var assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).ToArray();
        foreach (var assembly in assemblies) Validate(assembly);
        return new
        {
            Pairs = pairs, Framework = RuntimeInformation.FrameworkDescription,
            Environment = new
            {
                RuntimeInformation.OSDescription, RuntimeInformation.ProcessArchitecture,
                Version = System.Environment.Version.ToString(), ProcessPath = System.Environment.ProcessPath,
                ProcessPathSha256 = Hash(System.Environment.ProcessPath!),
                NUGET_PACKAGES = System.Environment.GetEnvironmentVariable("NUGET_PACKAGES"),
                NUGET_HTTP_CACHE_PATH = System.Environment.GetEnvironmentVariable("NUGET_HTTP_CACHE_PATH"),
            },
            LoadedAssemblies = assemblies.OrderBy(a => a.FullName, StringComparer.Ordinal).Select(Record).ToArray(),
            AssertionAssembly = Record(typeof(Assert).Assembly),
            NativeAssets = Array.Empty<object>(),
        };
    }

    private void Loaded(object? sender, AssemblyLoadEventArgs args)
    { Validate(args.LoadedAssembly); Loads.Add(Record(args.LoadedAssembly)); }

    private void Validate(Assembly assembly)
    {
        Assert.False(assembly.IsDynamic);
        var location = Path.GetFullPath(assembly.Location);
        Assert.True(File.Exists(location));
        if (IsFramework(location)) return;
        var relative = Path.GetRelativePath(root, location).Replace('\\', '/');
        var matches = identity["runtime"]!.AsArray().Concat(identity["inputs"]!.AsArray())
            .Where(e => e!["path"]!.GetValue<string>() == relative).ToArray();
        Assert.NotEmpty(matches);
        Assert.All(matches, e => Assert.Equal(e!["sha256"]!.GetValue<string>(), Hash(location)));
    }

    private bool IsFramework(string location) => location.StartsWith(frameworkDirectory + Path.DirectorySeparatorChar,
        StringComparison.OrdinalIgnoreCase);

    private object Record(Assembly assembly) => new
    {
        assembly.FullName, assembly.Location, Sha256 = Hash(assembly.Location),
        Framework = IsFramework(assembly.Location),
        PdbPresent = File.Exists(Path.ChangeExtension(assembly.Location, ".pdb")),
        FileVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(assembly.Location).FileVersion,
    };

    public void Dispose() => AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
}
