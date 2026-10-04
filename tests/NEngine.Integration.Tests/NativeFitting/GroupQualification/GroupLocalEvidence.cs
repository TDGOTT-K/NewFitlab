using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.GroupQualification;

internal static class GroupLocalEvidence
{
    internal static void Write(EffectFixture f, string output)
    {
        var original = new StaticDataFixture();
        var changes = new JsonArray();
        foreach (var pair in f.Files.Content)
        {
            if (!pair.Key.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var before = StaticDataFixture.Lines(original.Content[pair.Key])
                .Select(l => JsonNode.Parse(l)!).ToDictionary(r => r["_key"]!.GetValue<int>());
            var line = 0;
            foreach (var text in StaticDataFixture.Lines(pair.Value))
            {
                line++;
                var after = JsonNode.Parse(text)!;
                before.TryGetValue(after["_key"]!.GetValue<int>(), out var prior);
                if (JsonNode.DeepEquals(prior, after)) continue;
                changes.Add(new JsonObject { ["File"] = pair.Key, ["Line"] = line,
                    ["OriginalRecord"] = prior?.DeepClone(), ["AlteredRecord"] = after });
            }
        }
        var raw = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(Hash(raw), Hash(loaded));
        foreach (var file in original.Manifest["files"]!.AsArray())
            Assert.Equal(file!["sha256"]!.GetValue<string>(),
                Hash(Path.Combine(StaticDataFixture.DirectoryPath, "files", file["path"]!.GetValue<string>())));
        File.WriteAllText(Path.Combine(output, "control.json"), Serialize(new
        {
            Label = "ALTERED CONTROL", Changes = changes, T113Admitted = true, T114Admitted = true,
            f.Plan.InputSha256, f.Plan.SubsetSha256, f.Plan.SourceManifestSha256,
            RawCore = raw, RawCoreSha256 = Hash(raw), LoadedCore = loaded, LoadedCoreSha256 = Hash(loaded),
            OriginalsUnchanged = true, OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes),
        })!.ToJsonString());
    }

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
}
