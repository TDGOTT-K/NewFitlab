using System.Runtime.InteropServices;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

internal static class MissileFlightIdentity
{
    internal static object Read()
    {
        var root = StaticDataFixture.Root;
        var raw = Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        var capture = typeof(MissileFlightCapture).Assembly.Location;
        var probe = Path.Combine(root, "docs/requests/T159/bin/Release/net10.0/Probe.dll");
        Assert.Equal(WeaponCapture.Hash(raw), WeaponCapture.Hash(loaded));
        Assert.Equal(WeaponCapture.Hash(Path.ChangeExtension(raw, ".pdb")),
            WeaponCapture.Hash(Path.ChangeExtension(loaded, ".pdb")));
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveFitting.cs"] = "172-178,236-264,847-853,866-894,995-1010",
            ["Dogma/EveCompiledFit.cs"] = "1-48", ["Dogma/DogmaGraph.cs"] = "1-167",
            ["Dogma/EveFittingGraphSnapshot.cs"] = "1-44", ["MissileApplication.cs"] = "8-14",
            ["Data/Sde.cs"] = "1-125,263-299", ["Serialization.cs"] = "1-34",
        };
        var sources = Directory.GetFiles(Path.Combine(root,
            "tests/NEngine.Integration.Tests/NativeFitting/MissileFlightReference"), "*.cs")
            .Select(p => Path.GetRelativePath(root, p).Replace('\\', '/'))
            .Concat(new[] { "docs/requests/T159/Program.cs", "docs/requests/T159/Probe.csproj" })
            .Order(StringComparer.Ordinal).ToArray();
        var auxiliaries = new[]
        {
            "tests/NEngine.Integration.Tests/EveStaticData/StaticDataFixture.cs",
            "tests/NEngine.Integration.Tests/NativeFitting/HullReference/HullCapture.cs",
            "tests/NEngine.Integration.Tests/NativeFitting/HullReference/HullJson.cs",
            "tests/NEngine.Integration.Tests/NativeFitting/QualificationReference/CalibrationCapture.cs",
        }.Concat(new[] { "WeaponCapture", "WeaponCases", "WeaponFixture", "WeaponSources", "WeaponStore",
            "WeaponSourceAssertions" }.Select(name =>
                "tests/NEngine.Integration.Tests/NativeFitting/WeaponSourceReference/" + name + ".cs"))
            .Order(StringComparer.Ordinal).ToArray();
        return new
        {
            FrozenCommit = StaticDataFixture.Commit,
            Runtime = RuntimeInformation.FrameworkDescription, Architecture = RuntimeInformation.ProcessArchitecture,
            SDK = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(Path.Combine(root, "global.json"))),
            OriginalManifestSha256 = WeaponCapture.Hash(Path.Combine(StaticDataFixture.DirectoryPath, "manifest.json")),
            OriginalFiles = new StaticDataFixture().Manifest["files"],
            InputSha256 = StaticDataFixture.Hash(MissileFlightCases.Input()),
            RawCoreSha256 = WeaponCapture.Hash(raw), LoadedCoreSha256 = WeaponCapture.Hash(loaded),
            RawPdbSha256 = WeaponCapture.Hash(Path.ChangeExtension(raw, ".pdb")),
            LoadedPdbSha256 = WeaponCapture.Hash(Path.ChangeExtension(loaded, ".pdb")),
            CaptureAssemblySha256 = WeaponCapture.Hash(capture),
            CapturePdbSha256 = WeaponCapture.Hash(Path.ChangeExtension(capture, ".pdb")),
            ProbeAssemblySha256 = WeaponCapture.Hash(probe),
            ProbePdbSha256 = WeaponCapture.Hash(Path.ChangeExtension(probe, ".pdb")),
            FrozenSources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = WeaponCapture.Hash(Path.Combine(root, "oracle/raw/src/src/NEngine.Core", p.Key)) }),
            NewSources = sources.Select(p => new { Path = p, Sha256 = WeaponCapture.Hash(Path.Combine(root, p)) }),
            AuxiliarySources = auxiliaries.Select(p => new
                { Path = p, Sha256 = WeaponCapture.Hash(Path.Combine(root, p)) }),
            CaptureDocuments = MissileFlightPdb.Bind(capture, "Capture", sources.Concat(auxiliaries)
                .Where(p => p.StartsWith("tests/", StringComparison.Ordinal))),
            ProbeDocuments = MissileFlightPdb.Bind(probe, "Probe", new[] { "docs/requests/T159/Program.cs" }),
            Locks = new[] { "global.json", "tests/NEngine.Integration.Tests/packages.lock.json",
                "docs/requests/T159/packages.lock.json" }.Select(p => new
                { Path = p, Sha256 = WeaponCapture.Hash(Path.Combine(root, p)) }),
        };
    }
}
