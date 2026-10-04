using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;

public static class FinalWeaponCapture
{
    public static void Run(string output)
    {
        var prefix = Path.GetFullPath(Path.Combine(StaticDataFixture.Root, ".tools/T157-capture"))
            + Path.DirectorySeparatorChar;
        Assert.StartsWith(prefix, output, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(output));
        HullCapture.CheckOriginals();
        Directory.CreateDirectory(output);
        FinalWeaponIdentity.SaveRuntime(output);
        WeaponCapture.Write(output, "identity.json", FinalWeaponIdentity.Read());
        var original = new StaticDataFixture();
        File.WriteAllBytes(Path.Combine(output, "original-manifest.json"), original.ManifestBytes);
        File.Copy(Path.Combine(StaticDataFixture.Root,
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/native-graphs.json"),
            Path.Combine(output, "source-manifest.json"), false);
        SaveFiles(Path.Combine(output, "original-files"), original);
        foreach (var c in FinalWeaponCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var changes = new JsonArray();
            var files = WeaponCases.Files(c, changes);
            var input = WeaponCases.Input(c);
            FinalWeaponControls.Verify(c, files, changes);
            var data = files.Compile();
            var instance = data.Data is null ? null : EveFitInstanceAdmission.Compile(input, data.Data);
            File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            SaveFiles(Path.Combine(directory, "files"), files);
            WeaponCapture.Write(directory, "admission.json", new
            {
                T113Failure = data.Error, T114Failure = instance?.Error,
                T113Admitted = data.Data is not null, T114Admitted = instance?.Plan is not null,
                NoPlan = instance?.Plan is null, Data = data.Data, Plan = instance?.Plan,
            });
            if (instance?.Plan is null)
            {
                WeaponCapture.Write(directory, "observed.json", new
                {
                    Analysis = (object?)null, Compile = (object?)null,
                    T113Failure = data.Error, T114Failure = instance?.Error, NoPlan = true,
                    PublicAnalyzeExecuted = false, PublicCompileExecuted = false,
                });
                Console.WriteLine(c.Id + ": admission rejected");
                continue;
            }
            using var fixture = new WeaponFixture(files, input);
            WeaponCapture.Write(directory, "fixture-plan.json", fixture.Plan);
            WeaponStore.Save(directory, fixture.DirectoryPath, files);
            var observed = FinalWeaponObservation.Read(fixture, c, changes);
            WeaponCapture.Write(directory, "observed.json", observed);
            Console.WriteLine(c.Id + ": Analyze=" + observed["AnalyzeFailure"]?.ToJsonString()
                + "; Compile=" + observed["CompileFailure"]?.ToJsonString());
        }
        HullCapture.CheckOriginals();
        WeaponCapture.Write(output, "receipt.json", new { Cases = FinalWeaponCases.All.Select(c => c.Id),
            Identity = FinalWeaponIdentity.Read(), OriginalsUnchanged = true,
            CaptureAssembly = typeof(FinalWeaponCapture).Assembly.Location,
            CaptureAssemblySha256 = WeaponCapture.Hash(typeof(FinalWeaponCapture).Assembly.Location) });
    }

    private static void SaveFiles(string directory, StaticDataFixture files)
    {
        Directory.CreateDirectory(directory);
        foreach (var (path, bytes) in files.Content)
        {
            var target = Path.Combine(directory, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
        }
    }
}
