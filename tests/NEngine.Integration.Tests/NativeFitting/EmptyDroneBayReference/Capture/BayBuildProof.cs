using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal static class BayBuildProof
{
    internal static void Run(string root, string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        var identity = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root,
            "docs/requests/T174/identity.json")))!.AsObject();
        var closure = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root,
            "docs/requests/T174/compile-closure.json")))!.AsObject();
        BayRuntime.CheckInputs(root, "docs/requests/T174/capture-plan.json", identity);
        using var runtime = new BayRuntime(root, identity);
        BayJson.Write(output, "runtime.json", runtime.Verify(output));
        var projects = closure["projects"]!.AsArray();
        var pairs = new List<object>();
        var mappings = new List<object>();
        foreach (var project in projects)
        {
            var name = project!["project"]!.GetValue<string>();
            var properties = project["evaluation"]!["Properties"]!;
            var implementation = properties["TargetPath"]!.GetValue<string>();
            var stem = Path.GetFileNameWithoutExtension(name);
            pairs.Add(BayPdb.Proof(root, implementation, "build-" + stem, identity, output));
            foreach (var record in project["compiler_inputs"]!.AsArray())
                Assert.Equal(record!["sha256"]!.GetValue<string>(),
                    BayRuntime.Hash(record["actual_path"]!.GetValue<string>()));
            foreach (var item in project["evaluation"]!["Items"]!["ReferencePathWithRefAssemblies"]!.AsArray())
            {
                var ownerPath = item!["MSBuildSourceProjectFile"]?.GetValue<string>();
                if (string.IsNullOrEmpty(ownerPath)) continue;
                var owner = Assert.Single(projects, p => Path.GetFullPath(Path.Combine(root,
                    p!["project"]!.GetValue<string>())).Equals(Path.GetFullPath(ownerPath),
                        StringComparison.OrdinalIgnoreCase))!;
                var ownerProperties = owner["evaluation"]!["Properties"]!;
                var reference = item["FullPath"]!.GetValue<string>();
                var ownerDll = ownerProperties["TargetPath"]!.GetValue<string>();
                var ownerRef = ownerProperties["TargetRefPath"]!.GetValue<string>();
                Assert.True(SamePath(reference, ownerDll) || SamePath(reference, ownerRef),
                    "Compiler reference has no declared project output: " + reference);
                var runtimeDll = identity["runtime"]!.AsArray().SingleOrDefault(e =>
                    Path.GetFileName(e!["path"]!.GetValue<string>()) == Path.GetFileName(ownerDll));
                if (runtimeDll is not null)
                    Assert.Equal(BayRuntime.Hash(ownerDll), runtimeDll["sha256"]!.GetValue<string>());
                mappings.Add(new
                {
                    Consumer = name, SourceProject = owner["project"]!.GetValue<string>(),
                    CompilerReference = reference, CompilerReferenceSha256 = BayRuntime.Hash(reference),
                    Implementation = ownerDll, ImplementationSha256 = BayRuntime.Hash(ownerDll),
                    ReferenceAssembly = SamePath(reference, ownerRef),
                    RuntimeCopy = runtimeDll?["path"]?.GetValue<string>(),
                });
            }
        }
        var analyzerProject = Assert.Single(projects, p => p!["project"]!.GetValue<string>() ==
            "src/NEngine.Analyzers/NEngine.Analyzers.csproj")!;
        var analyzerPath = analyzerProject["evaluation"]!["Properties"]!["TargetPath"]!.GetValue<string>();
        var usages = projects.SelectMany(p => p!["analyzers"]!.AsArray()).Where(a =>
            SamePath(a!["actual_path"]!.GetValue<string>(), analyzerPath)).ToArray();
        Assert.Equal(2, usages.Length);
        Assert.All(usages, a =>
        {
            Assert.Equal(BayRuntime.Hash(analyzerPath), a!["sha256"]!.GetValue<string>());
            Assert.Equal(BayRuntime.Hash(Path.ChangeExtension(analyzerPath, ".pdb")),
                a["pdb"]!["sha256"]!.GetValue<string>());
        });
        var negatives = Negatives(root, output, identity, projects, analyzerPath);
        BayRuntime.CheckInputs(root, "docs/requests/T174/capture-plan.json", identity);
        BayJson.Write(output, "build-provenance.json", new
        {
            AcceptanceEvidence = false, CaptureExecuted = false, Projects = pairs,
            ProjectReferenceMappings = mappings, AnalyzerUsages = usages.Length, NegativeChecks = negatives,
        });
        Console.WriteLine($"Validated {projects.Count} build DLL/PDB pairs and {mappings.Count} project references.");
    }

    private static object[] Negatives(string root, string output, JsonObject identity,
        JsonArray projects, string analyzer)
    {
        var sdkReference = projects.SelectMany(p => p!["compiler_references"]!.AsArray()).First(r =>
            r!["actual_path"]!.GetValue<string>().Contains("Microsoft.NETCore.App.Ref", StringComparison.Ordinal))!;
        var missing = identity.DeepClone().AsObject();
        var omitted = missing["inputs"]!.AsArray().Single(e => e!["path"]!.GetValue<string>() ==
            sdkReference["saved_path"]!.GetValue<string>());
        missing["inputs"]!.AsArray().Remove(omitted);
        var missingError = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() =>
            BayRuntime.CheckInputs(root, "docs/requests/T174/capture-plan.json", missing));
        var wrongPair = Path.Combine(output, "negative-pdb");
        Directory.CreateDirectory(wrongPair);
        var dll = Path.Combine(wrongPair, "NEngine.Analyzers.dll");
        File.Copy(analyzer, dll);
        var kernel = Assert.Single(projects, p => p!["project"]!.GetValue<string>() ==
            "src/NEngine.Kernel/NEngine.Kernel.csproj")!;
        File.Copy(Path.ChangeExtension(kernel["evaluation"]!["Properties"]!["TargetPath"]!.GetValue<string>(),
            ".pdb"), Path.ChangeExtension(dll, ".pdb"));
        var pdbError = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() =>
            BayPdb.Proof(root, dll, "wrong-analyzer-pdb", identity, wrongPair));
        var changedRoot = Path.Combine(output, "negative-source");
        var analyzerProject = Assert.Single(projects, p => p!["project"]!.GetValue<string>() ==
            "src/NEngine.Analyzers/NEngine.Analyzers.csproj")!;
        foreach (var item in analyzerProject["compiler_inputs"]!.AsArray().Where(r =>
            r!["kind"]!.GetValue<string>() == "source"))
        {
            var relative = item!["saved_path"]!.GetValue<string>();
            var target = Path.Combine(changedRoot, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(root, relative), target);
        }
        File.AppendAllText(Path.Combine(changedRoot, "src/NEngine.Analyzers/HotPathAnalyzer.cs"),
            "\n// Deliberate checksum mismatch in an isolated copied source.\n");
        var sourceError = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() =>
            BayPdb.Proof(changedRoot, analyzer, "wrong-analyzer-source", identity, changedRoot));
        return [new { Kind = "omitted-sdk-reference", Error = missingError.ToString() },
            new { Kind = "analyzer-pdb-mismatch", Error = pdbError.ToString() },
            new { Kind = "analyzer-source-checksum-mismatch", Error = sourceError.ToString() }];
    }

    private static bool SamePath(string left, string right) => Path.GetFullPath(left).Equals(
        Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
}
