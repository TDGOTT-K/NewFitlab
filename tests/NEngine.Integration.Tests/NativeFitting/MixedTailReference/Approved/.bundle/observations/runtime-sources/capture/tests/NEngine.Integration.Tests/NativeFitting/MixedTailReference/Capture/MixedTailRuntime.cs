using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

internal static class MixedTailRuntime
{
    internal static string Hash(string path) => StaticDataFixture.Hash(File.ReadAllBytes(path));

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
                        .Select(p => Path.GetRelativePath(root, p).Replace('\\', '/'))
                    : new[] { name };
                foreach (var path in paths) entries.Add(path, role);
            }
        var actual = new JsonArray(entries.Select(p => (JsonNode?)Entry(root, p.Key, "role", p.Value)).ToArray());
        HullJson.Equal(identity["inputs"], actual, "runtime/complete-input-identity");
        var runtime = new JsonArray(plan["runtime"]!.AsObject().OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => (JsonNode?)Entry(root, p.Value!.GetValue<string>(), "slot", p.Key)).ToArray());
        HullJson.Equal(identity["runtime"], runtime, "runtime/complete-binary-identity");
    }

    private static JsonObject Entry(string root, string path, string field, string value)
        => new() { ["path"] = path, ["bytes"] = new FileInfo(Path.Combine(root, path)).Length,
            ["sha256"] = Hash(Path.Combine(root, path)), [field] = value };

    internal static object VerifyLoaded(string root, JsonObject identity, string output)
    {
        var runtime = identity["runtime"]!.AsArray();
        var assemblies = new List<(string Slot, Assembly Assembly)>
        {
            ("capture", Assembly.GetExecutingAssembly()), ("loaded-oracle", typeof(EveFitting).Assembly),
        };
        // Explicitly load the declared production dependency closure and bind its actual loaded locations.
        foreach (var (slot, name) in new[] { ("admission", "NEngine.Admission"), ("kernel", "NEngine.Kernel"),
            ("dogma", "NEngine.Dogma"), ("rules-eve", "NEngine.Rules.Eve") })
            assemblies.Add((slot, Assembly.Load(name)));
        var proofs = new List<object>();
        foreach (var (slot, assembly) in assemblies)
        {
            var entry = runtime.Single(e => e!["slot"]!.GetValue<string>() == slot + ".dll")!;
            Assert.Equal(Path.GetFullPath(Path.Combine(root, entry["path"]!.GetValue<string>())),
                Path.GetFullPath(assembly.Location), ignoreCase: true);
            proofs.Add(PdbProof(root, assembly.Location, slot, identity, output));
        }
        var raw = runtime.Single(e => e!["slot"]!.GetValue<string>() == "raw-oracle.dll")!;
        var loaded = runtime.Single(e => e!["slot"]!.GetValue<string>() == "loaded-oracle.dll")!;
        Assert.Equal(raw["sha256"]!.GetValue<string>(), loaded["sha256"]!.GetValue<string>());
        Assert.Equal(runtime.Single(e => e!["slot"]!.GetValue<string>() == "raw-oracle.pdb")!["sha256"]!
                .GetValue<string>(),
            runtime.Single(e => e!["slot"]!.GetValue<string>() == "loaded-oracle.pdb")!["sha256"]!
                .GetValue<string>());
        proofs.Add(PdbProof(root, Path.Combine(root, raw["path"]!.GetValue<string>()),
            "raw-oracle", identity, output));
        var assertionAssembly = typeof(Assert).Assembly.Location;
        var assertionInput = identity["inputs"]!.AsArray().Single(e =>
            e!["path"]!.GetValue<string>().EndsWith("/xunit.v3.assert.dll", StringComparison.Ordinal))!;
        Assert.Equal(Path.GetFullPath(Path.Combine(root, assertionInput["path"]!.GetValue<string>())),
            Path.GetFullPath(assertionAssembly), ignoreCase: true);
        Assert.Equal(assertionInput["sha256"]!.GetValue<string>(), Hash(assertionAssembly));
        return new { Pairs = proofs, Framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            LoadedAssemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic)
                .OrderBy(a => a.FullName, StringComparer.Ordinal).Select(a => new
                { a.FullName, a.Location, Sha256 = string.IsNullOrEmpty(a.Location) ? null : Hash(a.Location) }) };
    }

    private static object PdbProof(string root, string dll, string slot, JsonObject identity, string output)
    {
        var pdb = Path.ChangeExtension(dll, ".pdb");
        using var peStream = File.OpenRead(dll);
        using var pe = new PEReader(peStream);
        using var pdbStream = File.OpenRead(pdb);
        using var provider = MetadataReaderProvider.FromPortablePdbStream(pdbStream);
        var reader = provider.GetMetadataReader();
        var content = new BlobContentId(reader.DebugMetadataHeader!.Id);
        var debug = pe.ReadDebugDirectory().Single(e => e.Type == DebugDirectoryEntryType.CodeView);
        var code = pe.ReadCodeViewDebugDirectoryData(debug);
        Assert.Equal(content.Guid, code.Guid); Assert.Equal(content.Stamp, debug.Stamp); Assert.Equal(1, code.Age);
        var required = slot == "capture" ? identity["inputs"]!.AsArray().Where(e =>
            e!["path"]!.GetValue<string>().EndsWith(".cs", StringComparison.Ordinal)
            && (e["role"]!.GetValue<string>() == "auxiliary"
                || e["path"]!.GetValue<string>().Contains("MixedTailReference/Capture/", StringComparison.Ordinal)
                || e["path"]!.GetValue<string>() == "docs/requests/T168/Program.cs"))
            .Select(e => e!["path"]!.GetValue<string>()).ToArray() : [];
        var matched = new HashSet<string>(StringComparer.Ordinal);
        var documents = new List<object>();
        foreach (var handle in reader.Documents)
        {
            var document = reader.GetDocument(handle);
            var name = reader.GetString(document.Name).Replace('\\', '/');
            var algorithm = reader.GetGuid(document.HashAlgorithm);
            var checksum = reader.GetBlobBytes(document.Hash);
            var source = Source(root, name, identity);
            if (source is null)
            {
                Assert.True(slot is "loaded-oracle" or "raw-oracle"
                    && name.Contains("/obj/", StringComparison.Ordinal), "PDB source unavailable: " + name);
                documents.Add(new { Name = name, Source = (string?)null, Algorithm = algorithm,
                    Checksum = Convert.ToHexStringLower(checksum),
                    Availability = "frozen-generated-document-not-in-original-source-export" });
                continue;
            }
            var bytes = File.ReadAllBytes(source);
            var sha256 = new Guid("8829d00f-11b8-4213-878b-770e8597ac16");
            var sha1 = new Guid("ff1816ec-aa5e-4d10-87f7-6f4963833460");
            Assert.True(algorithm == sha256 || algorithm == sha1);
            Assert.Equal(checksum, algorithm == sha256 ? SHA256.HashData(bytes) : SHA1.HashData(bytes));
            var relative = Path.GetRelativePath(root, source).Replace('\\', '/');
            Assert.Contains(identity["inputs"]!.AsArray(), e => e!["path"]!.GetValue<string>() == relative);
            matched.Add(relative);
            if (required.Contains(relative, StringComparer.Ordinal)) Assert.Equal(sha256, algorithm);
            var saved = Path.Combine(output, "runtime-sources", slot, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
            File.WriteAllBytes(saved, bytes);
            documents.Add(new { Name = name, Source = relative, Algorithm = algorithm,
                Checksum = Convert.ToHexStringLower(checksum), Bytes = bytes.Length,
                Sha256 = StaticDataFixture.Hash(bytes),
                InInputIdentity = identity["inputs"]!.AsArray().Any(e =>
                    e!["path"]!.GetValue<string>() == relative) });
        }
        Assert.All(required, path => Assert.Contains(path, matched));
        return new { Slot = slot, Dll = Path.GetRelativePath(root, dll).Replace('\\', '/'),
            DllSha256 = Hash(dll), Pdb = Path.GetRelativePath(root, pdb).Replace('\\', '/'),
            PdbSha256 = Hash(pdb), CodeViewGuid = code.Guid, CodeViewStamp = debug.Stamp, code.Age,
            PortablePdbGuid = content.Guid, PortablePdbStamp = content.Stamp, Documents = documents };
    }

    private static string? Source(string root, string name, JsonObject identity)
    {
        var full = Path.GetFullPath(name);
        if (full.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase) && File.Exists(full)) return full;
        // Frozen source PDBs can name the coordinator's original checkout; bind only sealed source suffixes.
        var matches = identity["inputs"]!.AsArray().Select(e => e!["path"]!.GetValue<string>())
            .Where(p => p.EndsWith(".cs", StringComparison.Ordinal) && name.EndsWith("/" + p,
                StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length == 1) return Path.Combine(root, matches[0]);
        const string marker = "/src/NEngine.Core/";
        var index = name.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index >= 0)
        {
            var path = "oracle/raw/src/src/NEngine.Core/" + name[(index + marker.Length)..];
            if (File.Exists(Path.Combine(root, path))) return Path.Combine(root, path);
        }
        return null;
    }
}
