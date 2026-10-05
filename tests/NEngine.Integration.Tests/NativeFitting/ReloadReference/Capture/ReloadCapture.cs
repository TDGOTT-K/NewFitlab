using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ReloadReference;

public static class ReloadCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        var original = new StaticDataFixture();
        Save(Path.Combine(output, "original"), original);
        foreach (var c in ReloadCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var changes = new JsonArray();
            var files = ReloadCases.Files(c, changes);
            var input = ReloadCases.Input(c);
            Save(directory, files);
            File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
            var data = files.Compile();
            var instance = data.Data is null ? null : EveFitInstanceAdmission.Compile(input, data.Data);
            ReloadObservation.WriteCompressed(directory, "admission.json", new
            {
                T113Failure = data.Error, T114Failure = instance?.Error,
                T113Admitted = data.Data is not null, T114Admitted = instance?.Plan is not null,
                Data = data.Data, Plan = instance?.Plan,
            });
            ReloadObservation.Write(directory, "control.json", new
            {
                Case = c, Changes = changes,
                OriginalInputSha256 = StaticDataFixture.Hash(input),
                OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes),
                DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes),
                OriginalFiles = original.Manifest["files"], DerivedFiles = files.Manifest["files"],
            });
            if (instance?.Plan is null)
            {
                ReloadObservation.Write(directory, "observed.json", new
                {
                    Analysis = (object?)null, Compile = (object?)null, AnalyzeFailure = (object?)null,
                    CompileFailure = (object?)null, T113Failure = data.Error, T114Failure = instance?.Error,
                    PublicAnalyzeExecuted = false, PublicCompileExecuted = false, NoPlan = true,
                });
                Console.WriteLine(c.Id + ": no Plan; public entry points not executed");
                continue;
            }
            using var fixture = new WeaponFixture(files, input);
            ReloadObservation.WriteCompressed(directory, "fixture-plan.json", fixture.Plan);
            WeaponStore.Save(directory, fixture.DirectoryPath, files);
            var observed = ReloadObservation.Observe(fixture, input);
            ReloadObservation.Write(directory, "observed.json", observed);
            Console.WriteLine(c.Id + ": Analyze=" + observed["AnalyzeFailure"]?.ToJsonString()
                + "; Compile=" + observed["CompileFailure"]?.ToJsonString());
        }
        HullCapture.CheckOriginals();
    }

    private static void Save(string directory, StaticDataFixture files)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
        foreach (var (path, bytes) in files.Content)
        {
            var target = Path.Combine(directory, "files", path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
        }
    }
}
