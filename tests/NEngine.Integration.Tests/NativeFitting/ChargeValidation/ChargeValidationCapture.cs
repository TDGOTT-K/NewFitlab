using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeValidation;

// Explicit probe; ordinary tests never write or regenerate expectations.
public static class ChargeValidationCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output)); Directory.CreateDirectory(output);
        var raw = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll");
        Assert.Equal(Hash(raw), Hash(typeof(EveFitting).Assembly.Location));
        foreach (var id in ChargeControls.Ids)
        {
            var c = ChargeControls.Create(id);
            var directory = Path.Combine(output, id); Directory.CreateDirectory(directory);
            using var fixture = new EffectFixture(c.Files, c.Request);
            Write(directory, "control.json", ChargeCapture.Control(new(id), c.Files, c.Request, c.Changes,
                null, null, fixture.Plan));
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), c.Files.ManifestBytes);
            Write(directory, "input.json", c.Request);
            var actual = ChargeCapture.Observe(fixture, c.Request, out var full);
            Write(directory, "actual.json", actual);
            File.WriteAllText(Path.Combine(directory, "full-analysis.json"), full);
            foreach (var file in c.Files.Content)
            {
                var path = Path.Combine(directory, "files", file.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, file.Value);
            }
            Console.WriteLine(id + ": " + actual["AnalyzeFailure"]?.ToJsonString());
        }
        Write(output, "receipt.json", new { RawCoreSha256 = Hash(raw),
            LoadedCoreSha256 = Hash(typeof(EveFitting).Assembly.Location),
            TestAssemblySha256 = Hash(typeof(ChargeValidationCapture).Assembly.Location), Cases = ChargeControls.Ids });
    }
    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    private static void Write(string directory, string name, object value)
        => File.WriteAllText(Path.Combine(directory, name),
            JsonSerializer.Serialize(value, CalibrationCapture.Options));
}
