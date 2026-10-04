using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;

internal static class FinalWeaponIdentity
{
    internal static object Read()
    {
        var root = StaticDataFixture.Root;
        var raw = Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(WeaponCapture.Hash(raw), WeaponCapture.Hash(loaded));
        Assert.Equal(WeaponCapture.Hash(Path.ChangeExtension(raw, ".pdb")),
            WeaponCapture.Hash(Path.ChangeExtension(loaded, ".pdb")));
        var sourceManifest = Path.Combine(root, "tests/NEngine.Integration.Tests/Dogma/Fixtures/native-graphs.json");
        Assert.Equal(StaticDataFixture.SourceHash, WeaponCapture.Hash(sourceManifest));
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveFitting.cs"] = "172-178,236-264,662-669,866-893",
            ["Data/EveWeaponBaseline.cs"] = "1-81", ["Data/Sde.cs"] = "263-299",
            ["Dogma/EveCompiledFit.cs"] = "1-50", ["Turrets.cs"] = "29-34",
            ["MissileApplication.cs"] = "6-32", ["Attributes.cs"] = "189",
            ["Serialization.cs"] = "1-34", ["Fitting/Contracts.cs"] = "63-72",
        };
        return new
        {
            FrozenCommit = StaticDataFixture.Commit, RawCoreSha256 = WeaponCapture.Hash(raw),
            LoadedCoreSha256 = WeaponCapture.Hash(loaded),
            RawPdbSha256 = WeaponCapture.Hash(Path.ChangeExtension(raw, ".pdb")),
            LoadedPdbSha256 = WeaponCapture.Hash(Path.ChangeExtension(loaded, ".pdb")),
            OriginalManifestSha256 = WeaponCapture.Hash(Path.Combine(StaticDataFixture.DirectoryPath, "manifest.json")),
            OriginalFiles = new StaticDataFixture().Manifest["files"],
            SourceManifestSha256 = WeaponCapture.Hash(sourceManifest),
            Inputs = FinalWeaponCases.All.Take(2).Select(c => new
                { c.Id, Sha256 = StaticDataFixture.Hash(WeaponCases.Input(c)) }),
            Sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = WeaponCapture.Hash(Path.Combine(root, "oracle/raw/src/src/NEngine.Core", p.Key)) }),
            Locks = new[] { "global.json", "tests/NEngine.Integration.Tests/packages.lock.json",
                "docs/requests/T157/packages.lock.json" }.Select(p => FileIdentity(p)),
            CaptureSources = Directory.GetFiles(Path.Combine(root,
                "tests/NEngine.Integration.Tests/NativeFitting/FinalWeaponReference"), "*.cs")
                .Order(StringComparer.Ordinal).Select(p => FileIdentity(Path.GetRelativePath(root, p))),
            ProbeSources = new[] { "docs/requests/T157/Program.cs", "docs/requests/T157/Probe.csproj" }
                .Select(p => FileIdentity(p)),
            AuxiliarySources = new[]
            {
                "EveStaticData/StaticDataFixture.cs", "NativeFitting/HullReference/HullJson.cs",
                "NativeFitting/HullReference/HullCapture.cs",
                "NativeFitting/QualificationReference/CalibrationCapture.cs",
                "NativeFitting/WeaponSourceReference/WeaponCases.cs",
                "NativeFitting/WeaponSourceReference/WeaponFixture.cs",
                "NativeFitting/WeaponSourceReference/WeaponSources.cs",
                "NativeFitting/WeaponSourceReference/WeaponSourceAssertions.cs",
                "NativeFitting/WeaponSourceReference/WeaponStore.cs",
                "NativeFitting/WeaponSourceReference/WeaponCapture.cs",
            }.Select(p => FileIdentity("tests/NEngine.Integration.Tests/" + p)),
        };
    }

    internal static object FileIdentity(string relative) => new
    {
        Path = relative.Replace('\\', '/'),
        Bytes = new FileInfo(Path.Combine(StaticDataFixture.Root, relative)).Length,
        Sha256 = WeaponCapture.Hash(Path.Combine(StaticDataFixture.Root, relative)),
    };

    internal static void SaveRuntime(string output)
    {
        var root = StaticDataFixture.Root;
        var paths = new[] { typeof(FinalWeaponCapture).Assembly.Location,
            Path.Combine(root, "docs/requests/T157/bin/Release/net10.0/Probe.dll"),
            typeof(EveFitting).Assembly.Location, Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll") };
        var files = paths.SelectMany(p => new[] { p, Path.ChangeExtension(p, ".pdb") }).ToArray();
        var target = Path.Combine(output, "runtime");
        Directory.CreateDirectory(target);
        for (var index = 0; index < files.Length; index++)
            File.Copy(files[index], Path.Combine(target, index + "-" + Path.GetFileName(files[index])), false);
        foreach (var source in Directory.GetFiles(Path.Combine(root,
            "tests/NEngine.Integration.Tests/NativeFitting/FinalWeaponReference"), "*.cs"))
            File.Copy(source, Path.Combine(target, Path.GetFileName(source)), false);
        foreach (var name in new[] { "Program.cs", "Probe.csproj", "packages.lock.json" })
            File.Copy(Path.Combine(root, "docs/requests/T157", name), Path.Combine(target, name), false);
        File.Copy(Path.Combine(root, "global.json"), Path.Combine(target, "global.json"), false);
        File.Copy(Path.Combine(root, "tests/NEngine.Integration.Tests/packages.lock.json"),
            Path.Combine(target, "integration-packages.lock.json"), false);
        using var sdk = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!, "dotnet.exe"),
            Arguments = "--version", RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true,
        })!;
        var version = sdk.StandardOutput.ReadToEnd().Trim();
        sdk.WaitForExit(); Assert.Equal(0, sdk.ExitCode); Assert.Equal("10.0.401", version);
        WeaponCapture.Write(output, "runtime-identity.json", new { SdkVersion = version,
            Files = files.Select(p => FileIdentity(Path.GetRelativePath(root, p))) });
    }
}
