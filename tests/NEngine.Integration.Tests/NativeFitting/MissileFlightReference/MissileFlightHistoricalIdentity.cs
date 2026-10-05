using System.Text.Json.Nodes;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

// Consumers validate the approved capture's retained bytes; today's test assembly is a different artifact.
internal static class MissileFlightHistoricalIdentity
{
    private static string Root => StaticDataFixture.Root;
    private static string History => Path.Combine(Root, "docs/requests/T159/approved-history");
    private static string RuntimeFile(string name) => Path.Combine(History, "runtime", name);
    private static JsonNode Read(string path) => JsonNode.Parse(File.ReadAllBytes(path))!;
    private static string Text(JsonNode node, string field) => node[field]!.GetValue<string>();

    internal static string SourcePath(string path)
    {
        var name = Path.GetFileName(path);
        return name is "MissileFlightReferenceTests.cs" or "MissileFlightControlTests.cs"
            ? Path.Combine(History, "source-bytes", name + ".bin") : Path.Combine(Root, path);
    }

    internal static void Check(JsonNode identity)
    {
        var frozenIdentity = Path.Combine(Root,
            "tests/NEngine.Integration.Tests/NativeFitting/MissileFlightReference/identity.json");
        Assert.Equal(21837, new FileInfo(frozenIdentity).Length);
        Assert.Equal("0763a20b8979111348bf8ec6c5420dd98e0639a2a7c53c82ee888f220af7b5a7",
            WeaponCapture.Hash(frozenIdentity));
        var receiptPath = Path.Combine(History, "capture-receipt.json");
        Assert.Equal("35e94cbbe70f97dfd8a2975734311946d360d781a916ac31de9aee27ee40cd26",
            WeaponCapture.Hash(receiptPath));
        Assert.Equal("e05abf1ed47829bb231240b30fc9671a89a3ef2834eb4144b14dcfd638bccd40",
            WeaponCapture.Hash(RuntimeFile("manifest.json")));
        var receipt = Read(receiptPath);
        HullJson.Equal(identity, receipt["Identity"], "historical-receipt/Identity");
        Assert.Equal(MissileFlightCases.All.Select(c => c.Id),
            receipt["Cases"]!.AsArray().Select(c => c!.GetValue<string>()));
        Assert.True(receipt["OriginalsUnchanged"]!.GetValue<bool>());
        CheckRuntime(identity, receipt);
        CheckSources(identity);
        CheckDocuments(identity, receipt);
        CheckCurrentInputs(identity);
    }

    private static void CheckRuntime(JsonNode identity, JsonNode receipt)
    {
        var roles = new[] { "CaptureAssembly", "ProbeAssembly", "RawCore", "LoadedCore" };
        var names = roles.SelectMany(r => new[] { r + ".dll", r + ".pdb" }).ToArray();
        var manifest = Read(RuntimeFile("manifest.json")).AsArray();
        Assert.Equal(names, manifest.Select(f => Text(f!, "Name")));
        Assert.Equal(names.Append("manifest.json").Order(StringComparer.Ordinal),
            Directory.GetFiles(Path.Combine(History, "runtime")).Select(Path.GetFileName)
                .Order(StringComparer.Ordinal));
        foreach (var role in roles)
        {
            foreach (var extension in new[] { ".dll", ".pdb" })
            {
                var name = role + extension;
                var entry = Assert.Single(manifest, f => Text(f!, "Name") == name)!;
                Assert.Equal(role, Text(entry, "Kind"));
                Assert.Equal(Path.ChangeExtension(Text(receipt, role), extension), Text(entry, "Path"));
                Assert.Equal(entry["Bytes"]!.GetValue<long>(), new FileInfo(RuntimeFile(name)).Length);
                var hash = WeaponCapture.Hash(RuntimeFile(name));
                Assert.Equal(Text(entry, "Sha256"), hash);
                var field = extension == ".dll" ? role + "Sha256" : role switch
                {
                    "CaptureAssembly" => "CapturePdbSha256", "ProbeAssembly" => "ProbePdbSha256",
                    "RawCore" => "RawPdbSha256", _ => "LoadedPdbSha256",
                };
                Assert.Equal(Text(identity, field), hash);
            }
            MissileFlightHistoricalPdb.CheckPair(RuntimeFile(role + ".dll"), RuntimeFile(role + ".pdb"));
        }
        Assert.Equal(Text(identity, "RawCoreSha256"), Text(identity, "LoadedCoreSha256"));
        Assert.Equal(Text(identity, "RawPdbSha256"), Text(identity, "LoadedPdbSha256"));
    }

    internal static void CheckSources(JsonNode identity)
    {
        var prefix = "tests/NEngine.Integration.Tests/NativeFitting/MissileFlightReference/";
        var captureNames = new[] { "Capture", "Cases", "ControlTests", "Identity", "Pdb", "ReferenceTests",
            "Sources" };
        var newPaths = captureNames.Select(n => prefix + "MissileFlight" + n + ".cs")
            .Concat(new[] { "docs/requests/T159/Program.cs", "docs/requests/T159/Probe.csproj" });
        Assert.Equal(newPaths.Order(StringComparer.Ordinal),
            identity["NewSources"]!.AsArray().Select(s => Text(s!, "Path")));
        var auxiliaries = new[]
        {
            "tests/NEngine.Integration.Tests/EveStaticData/StaticDataFixture.cs",
            "tests/NEngine.Integration.Tests/NativeFitting/HullReference/HullCapture.cs",
            "tests/NEngine.Integration.Tests/NativeFitting/HullReference/HullJson.cs",
            "tests/NEngine.Integration.Tests/NativeFitting/QualificationReference/CalibrationCapture.cs",
        }.Concat(new[] { "WeaponCapture", "WeaponCases", "WeaponFixture", "WeaponSources", "WeaponStore",
            "WeaponSourceAssertions" }.Select(n =>
                "tests/NEngine.Integration.Tests/NativeFitting/WeaponSourceReference/" + n + ".cs"));
        Assert.Equal(auxiliaries.Order(StringComparer.Ordinal),
            identity["AuxiliarySources"]!.AsArray().Select(s => Text(s!, "Path")));
        foreach (var source in identity["NewSources"]!.AsArray().Concat(identity["AuxiliarySources"]!.AsArray()))
            Assert.Equal(Text(source!, "Sha256"), WeaponCapture.Hash(SourcePath(Text(source!, "Path"))));
    }

    private static string CapturedRoot(JsonNode receipt)
    {
        var raw = Text(receipt, "RawCore").Replace('\\', '/');
        const string suffix = "/oracle/raw/bin/NEngine.Core.dll";
        Assert.EndsWith(suffix, raw, StringComparison.Ordinal);
        return raw[..^suffix.Length];
    }

    private static JsonArray CaptureSources(JsonNode identity) => new(identity["NewSources"]!.AsArray()
        .Concat(identity["AuxiliarySources"]!.AsArray())
        .Where(s => Text(s!, "Path").StartsWith("tests/", StringComparison.Ordinal))
        .Select(s => s!.DeepClone()).ToArray());

    private static void CheckDocuments(JsonNode identity, JsonNode receipt)
    {
        Assert.Equal(17, identity["CaptureDocuments"]!.AsArray().Count);
        Assert.Single(identity["ProbeDocuments"]!.AsArray());
        MissileFlightHistoricalPdb.CheckDocuments(RuntimeFile("CaptureAssembly.pdb"), "Capture",
            CapturedRoot(receipt), identity["CaptureDocuments"]!.AsArray(), CaptureSources(identity));
        var probeSource = Assert.Single(identity["NewSources"]!.AsArray(),
            s => Text(s!, "Path") == "docs/requests/T159/Program.cs")!;
        MissileFlightHistoricalPdb.CheckDocuments(RuntimeFile("ProbeAssembly.pdb"), "Probe",
            CapturedRoot(receipt), identity["ProbeDocuments"]!.AsArray(), new JsonArray(probeSource.DeepClone()));
    }

    private static void CheckCurrentInputs(JsonNode identity)
    {
        Assert.Equal(StaticDataFixture.Commit, Text(identity, "FrozenCommit"));
        var original = new StaticDataFixture();
        HullCapture.CheckOriginals();
        Assert.Equal(31, identity["OriginalFiles"]!.AsArray().Count);
        HullJson.Equal(original.Manifest["files"], identity["OriginalFiles"], "original-files");
        Assert.Equal(WeaponCapture.Hash(Path.Combine(StaticDataFixture.DirectoryPath, "manifest.json")),
            Text(identity, "OriginalManifestSha256"));
        Assert.Equal(StaticDataFixture.Hash(MissileFlightCases.Input()), Text(identity, "InputSha256"));
        HullJson.Equal(Read(Path.Combine(Root, "global.json")), identity["SDK"], "SDK");
        Assert.Equal(new[] { "global.json", "tests/NEngine.Integration.Tests/packages.lock.json",
            "docs/requests/T159/packages.lock.json" },
            identity["Locks"]!.AsArray().Select(s => Text(s!, "Path")));
        foreach (var source in identity["Locks"]!.AsArray())
            Assert.Equal(Text(source!, "Sha256"), WeaponCapture.Hash(Path.Combine(Root, Text(source!, "Path"))));
        Assert.Equal(new[] { "Dogma/EveFitting.cs", "Dogma/EveCompiledFit.cs", "Dogma/DogmaGraph.cs",
            "Dogma/EveFittingGraphSnapshot.cs", "MissileApplication.cs", "Data/Sde.cs", "Serialization.cs" },
            identity["FrozenSources"]!.AsArray().Select(s => Text(s!, "Path")));
        foreach (var source in identity["FrozenSources"]!.AsArray())
            Assert.Equal(Text(source!, "Sha256"),
                WeaponCapture.Hash(Path.Combine(Root, "oracle/raw/src/src/NEngine.Core", Text(source!, "Path"))));
        var raw = Path.Combine(Root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(Text(identity, "RawCoreSha256"), WeaponCapture.Hash(raw));
        Assert.Equal(Text(identity, "RawPdbSha256"), WeaponCapture.Hash(Path.ChangeExtension(raw, ".pdb")));
        Assert.Equal(Text(identity, "LoadedCoreSha256"), WeaponCapture.Hash(loaded));
        Assert.Equal(Text(identity, "LoadedPdbSha256"), WeaponCapture.Hash(Path.ChangeExtension(loaded, ".pdb")));
    }

    internal static void CheckCorruptions(JsonNode identity)
    {
        Assert.IsAssignableFrom<XunitException>(Record.Exception(() => MissileFlightHistoricalPdb.CheckPair(
            RuntimeFile("CaptureAssembly.dll"), RuntimeFile("ProbeAssembly.pdb"))));
        var altered = identity.DeepClone();
        altered["CaptureDocuments"]![0]!["DocumentChecksum"] = new string('0', 64);
        Assert.IsAssignableFrom<XunitException>(Record.Exception(() => CheckDocuments(altered,
            Read(Path.Combine(History, "capture-receipt.json")))));
        altered = identity.DeepClone();
        altered["NewSources"]![0]!["Sha256"] = new string('0', 64);
        Assert.IsAssignableFrom<XunitException>(Record.Exception(() => CheckSources(altered)));
    }
}
