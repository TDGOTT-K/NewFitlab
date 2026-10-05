using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

internal static class WeaponSourceAssertions
{
    internal static void Verify(EveFitInstancePlan plan, StaticDataFixture files, byte[] input)
    {
        Assert.Equal(StaticDataFixture.Hash(input), plan.InputSha256);
        Assert.Equal(StaticDataFixture.Hash(files.ManifestBytes), plan.Binding.ManifestSha256);
        Assert.Equal(StaticDataFixture.SourceHash, plan.SourceManifestSha256);
        Assert.Equal(files.Manifest["subsetSha256"]!.GetValue<string>(), plan.SubsetSha256);
        var lines = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var entry in files.Manifest["files"]!.AsArray())
        {
            var path = entry!["path"]!.GetValue<string>();
            var bytes = files.Content[path];
            Assert.Equal(entry["bytes"]!.GetValue<int>(), bytes.Length);
            Assert.Equal(entry["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            Assert.Equal(entry["gitBlob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
            using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
            var content = new List<string>();
            while (reader.ReadLine() is { } line) content.Add(line);
            lines.Add(path, content.ToArray());
        }
        foreach (var record in plan.Data.Records) Record(record);
        foreach (var definition in plan.Definitions) Record(definition.Record);
        foreach (var instance in plan.Instances)
        {
            if (instance.TypeSource is not null) Record(instance.TypeSource);
            foreach (var value in instance.Attributes.Values) Record(value.Source);
        }
        Assert.Equal(EveFitPendingStatus.Pending, plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Resources);

        void Record(EveStaticRecord record)
        {
            Assert.NotEmpty(record.Sources);
            foreach (var source in record.Sources)
            {
                var file = files.Manifest["files"]!.AsArray().Single(f =>
                    f!["path"]!.GetValue<string>() == source.File.Path)!;
                Assert.Equal(file["bytes"]!.GetValue<int>(), source.File.Bytes);
                Assert.Equal(file["sha256"]!.GetValue<string>(), source.File.Sha256);
                Assert.Equal(file["gitBlob"]!.GetValue<string>(), source.File.GitBlob);
                Assert.Equal(lines[source.File.Path][source.Line - 1], source.RawLine);
                var raw = JsonNode.Parse(source.RawLine)!;
                Assert.Equal(record.Id, raw["_key"]!.GetValue<int>());
                HullJson.Equal(raw, JsonNode.Parse(source.Raw.GetRawText()), "source/raw");
            }
        }
    }
}
