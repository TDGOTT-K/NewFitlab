using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillReference;

internal static class SkillSourceAssertions
{
    internal static void Verify(EveFitInstancePlan plan, StaticDataFixture files, JsonObject request)
    {
        var check = new SourceCheck(files);
        Assert.Equal(StaticDataFixture.Hash(InstanceFixture.Bytes(request)), plan.InputSha256);
        Assert.Equal(StaticDataFixture.Hash(files.ManifestBytes), plan.Binding.ManifestSha256);
        Assert.Equal(StaticDataFixture.SourceHash, plan.SourceManifestSha256);
        var material = files.Manifest["files"]!.AsArray()
            .OrderBy(f => f!["path"]!.GetValue<string>(), StringComparer.Ordinal)
            .Select(f => f!["path"]!.GetValue<string>() + "\0" + f["bytes"]!.GetValue<int>()
                + "\0" + f["sha256"]!.GetValue<string>() + "\n");
        Assert.Equal(StaticDataFixture.Hash(Encoding.UTF8.GetBytes(string.Concat(material))), plan.SubsetSha256);
        foreach (var item in plan.Instances.Where(i => i.TypeId != 0))
        {
            Assert.Equal(item.TypeId, item.TypeSource!.Id);
            check.Record(item.TypeSource);
            foreach (var pair in item.RequiredSkills)
            {
                var ids = new[] { (182, 277), (183, 278), (184, 279), (1285, 1286),
                    (1289, 1287), (1290, 1288) };
                var fields = ids.Single(p => item.Attributes.TryGetValue(p.Item1, out var value)
                    && value.Value == pair.Key);
                Explicit(item.Attributes[fields.Item1], fields.Item1, pair.Key, check);
                Explicit(item.Attributes[fields.Item2], fields.Item2, pair.Value, check);
            }
            if (item.CategoryId != 16) continue;
            var level = item.Attributes[280];
            var supplied = request["skills"]!.AsObject().TryGetPropertyValue(item.TypeId.ToString(), out var raw);
            Assert.Equal(supplied ? "pilot_skill_level" : "omitted_skill_policy_untrained", level.Origin);
            Assert.Equal(BitConverter.DoubleToInt64Bits(supplied ? raw!.GetValue<int>() : 0),
                BitConverter.DoubleToInt64Bits(level.Value));
            Assert.Same(item.TypeSource, level.Source);
        }
        check.Record(plan.Definitions.Single(a => a.Record.Id == 280).Record);
        foreach (var diagnostic in plan.Diagnostics)
        {
            Assert.Equal(EveFitInstanceDiagnosticKind.SkillRequired, diagnostic.Kind);
            Assert.Equal("/skills/" + diagnostic.SkillTypeId, diagnostic.Path);
            var target = plan.Instances.Single(i => i.Id == diagnostic.InstanceId);
            Assert.Equal(target.RequiredSkills[diagnostic.SkillTypeId], diagnostic.RequiredLevel);
            var skill = plan.Instances.Single(i => i.TypeId == diagnostic.SkillTypeId && i.CategoryId == 16);
            Assert.Equal((double)diagnostic.ActualLevel, skill.Attributes[280].Value);
            Assert.True(diagnostic.ActualLevel < diagnostic.RequiredLevel);
        }
    }

    private static void Explicit(EveFitInstanceValue value, int attribute, int expected, SourceCheck check)
    {
        check.Record(value.Source);
        Assert.Equal(EveStaticTable.TypeDogma, value.Source.Table);
        Assert.Equal($"typeDogma:{value.Source.Id}:{attribute}", value.Origin);
        foreach (var source in value.Source.Sources)
        {
            var raw = source.Raw.GetProperty("dogmaAttributes").EnumerateArray()
                .Single(a => a.GetProperty("attributeID").GetInt32() == attribute).GetProperty("value").GetDouble();
            Assert.Equal(BitConverter.DoubleToInt64Bits(raw), BitConverter.DoubleToInt64Bits(value.Value));
            Assert.Equal((double)expected, raw);
        }
    }

    // Local to one verification: hash each file and decode its lines once, still check every source reference.
    private sealed class SourceCheck(StaticDataFixture files)
    {
        private readonly Dictionary<string, (int Bytes, string Sha, string Blob, string[] Lines)> cache =
            new(StringComparer.Ordinal);

        internal void Record(EveStaticRecord record)
        {
            Assert.NotEmpty(record.Sources);
            foreach (var source in record.Sources)
            {
                if (!cache.TryGetValue(source.File.Path, out var original))
                {
                    var bytes = files.Content[source.File.Path];
                    using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
                    var lines = new List<string>();
                    while (reader.ReadLine() is { } line) lines.Add(line);
                    original = (bytes.Length, StaticDataFixture.Hash(bytes), StaticDataFixture.Blob(bytes),
                        lines.ToArray());
                    cache.Add(source.File.Path, original);
                }
                Assert.Equal(source.File.Bytes, original.Bytes);
                Assert.Equal(source.File.Sha256, original.Sha);
                Assert.Equal(source.File.GitBlob, original.Blob);
                Assert.InRange(source.Line, 1, original.Lines.Length);
                var rawLine = original.Lines[source.Line - 1];
                Assert.Equal(rawLine, source.RawLine);
                var parsed = JsonNode.Parse(rawLine)!;
                Assert.Equal(record.Id, parsed["_key"]!.GetValue<int>());
                SkillJson.Equal(parsed, JsonNode.Parse(source.Raw.GetRawText()));
            }
        }
    }
}
