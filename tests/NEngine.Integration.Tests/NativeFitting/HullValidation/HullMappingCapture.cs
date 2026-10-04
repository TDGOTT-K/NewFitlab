using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullValidation;

public static class HullMappingCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        Write(output, "identity.json", HullCapture.Identity());
        foreach (var id in HullMappingCases.All)
        {
            var directory = Path.Combine(output, id);
            Directory.CreateDirectory(directory);
            var changes = new System.Text.Json.Nodes.JsonArray();
            var files = HullMappingCases.Files(id, changes);
            var request = HullMappingCases.Request();
            files.Seal();
            var data = files.Compile();
            var instance = data.Data is null ? null
                : EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
            File.WriteAllBytes(Path.Combine(directory, "input.json"), InstanceFixture.Bytes(request));
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            foreach (var (path, bytes) in files.Content)
            {
                var destination = Path.Combine(directory, "files", path);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.WriteAllBytes(destination, bytes);
            }
            Write(directory, "control.json", HullCapture.Control(new HullCase(id), files, request, changes,
                data.Error, instance?.Error, instance?.Plan));
            if (instance?.Plan is null)
            {
                Write(directory, "actual.json", new { Analysis = (object?)null, AnalyzeFailure = (object?)null,
                    T113Failure = data.Error, T114Failure = instance?.Error, PublicAnalyzeExecuted = false });
                Console.WriteLine(id + ": admission rejected");
                continue;
            }
            var stores = Stores();
            using var fixture = new EffectFixture(files, request);
            Write(directory, "sources.json", new
            {
                Module = fixture.Plan.Instances.Single(i => i.CategoryId == 7),
                Definition = fixture.Plan.Definitions.Single(d => d.Record.Id == 161),
                Ship = fixture.Plan.Instances[1],
            });
            var actual = HullCapture.Observe(fixture, request);
            Write(directory, "actual.json", actual);
            CopyStore(Assert.Single(Stores().Except(stores, StringComparer.Ordinal)),
                Path.Combine(directory, "store"));
            Console.WriteLine(id + ": " + actual.ToJsonString());
        }
        HullCapture.CheckOriginals();
    }

    private static void CopyStore(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: false);
        }
    }
    private static string[] Stores()
    {
        var path = Path.Combine(StaticDataFixture.Root, "artifacts/T115");
        return Directory.Exists(path) ? Directory.GetDirectories(path) : [];
    }
    private static void Write(string directory, string name, object value)
        => File.WriteAllText(Path.Combine(directory, name),
            JsonSerializer.Serialize(value, CalibrationCapture.Options));
}
