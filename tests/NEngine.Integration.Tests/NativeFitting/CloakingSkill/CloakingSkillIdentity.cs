using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CloakingSkill;

internal static class CloakingSkillIdentity
{
    internal const string Package = "3685cac16cbfd378aacc4f47e263b9079cf31134";
    internal const string Prefix = "docs/requests/T900/rolling-source-preflight/C-cloaking/";
    internal const string Run = "run-eb3462b2c41d498ca574a8442d78e34b/";
    internal const string ManifestHash = "644f714bd13a86ce294b7b18da16ce508f817bef77b1a397af408ec370a224c9";
    internal const string IndexHash = "d199a9e8a7c7c5775c17dd5f8d9eefd3ac3396c9faae11b2c8455c1ab26e209c";
    internal const string ExternalRoot =
        "D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/worktrees/newfitlab/newfitlab-5/";

    internal static byte[] Read(string relative)
    {
        var indexBytes = File.ReadAllBytes(Path.Combine(ExternalRoot, Prefix, "ownership-index.json"));
        Assert.Equal(IndexHash, StaticDataFixture.Hash(indexBytes));
        var index = JsonNode.Parse(indexBytes)!;
        var path = Prefix + Run + relative;
        var entry = Assert.Single(index["files"]!.AsArray().Where(f => f!["path"]!.GetValue<string>() == path))!;
        var bytes = File.ReadAllBytes(Path.Combine(ExternalRoot, path));
        Assert.Equal("100644", entry["mode"]!.GetValue<string>());
        Assert.Equal(entry["bytes"]!.GetValue<int>(), bytes.Length);
        Assert.Equal(entry["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
        Assert.Equal(entry["blob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
        return bytes;
    }

    internal static JsonNode Json(string relative) => JsonNode.Parse(Read(relative))!;

    internal static void CompletePackage()
    {
        var bytes = File.ReadAllBytes(Path.Combine(ExternalRoot, Prefix, "ownership-index.json"));
        Assert.Equal(IndexHash, StaticDataFixture.Hash(bytes));
        var files = JsonNode.Parse(bytes)!["files"]!.AsArray();
        Assert.Equal(150, files.Count);
        foreach (var file in files)
        {
            var raw = File.ReadAllBytes(Path.Combine(ExternalRoot, file!["path"]!.GetValue<string>()));
            Assert.Equal("100644", file["mode"]!.GetValue<string>());
            Assert.Equal(file["bytes"]!.GetValue<int>(), raw.Length);
            Assert.Equal(file["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(raw));
            Assert.Equal(file["blob"]!.GetValue<string>(), StaticDataFixture.Blob(raw));
        }
        Assert.Equal(ManifestHash, StaticDataFixture.Hash(Read("derived-source-manifest.json")));
        Assert.Equal(31, Json("original-files.json").AsArray().Count);
        Assert.Equal(4729, Json("original-occurrences.json").AsArray().Count);
        Assert.Equal(7, Json("originating-files.json").AsArray().Count);
        Assert.Equal(91, Json("originating-occurrences.json").AsArray().Count);
        Assert.Equal(8, Json("supplement-occurrences.json").AsArray().Count);
        Assert.True(JsonNode.DeepEquals(Json("source-before.json"), Json("source-after.json")));
        Assert.Equal(0, Json("public.receipt.json")["exit_code"]!.GetValue<int>());
        Assert.False(Json("public.receipt.json")["timed_out"]!.GetValue<bool>());
        Assert.Equal(".NET 10.0.12", Json("runtime-before.json")["runtime"]!.GetValue<string>());
        Assert.Equal(Json("runtime-before.json")["core"]!["sha256"]!.GetValue<string>(),
            Json("runtime-after.json")["core"]!["sha256"]!.GetValue<string>());
    }

    // Independent specification encoding; no production identity method supplies expected values.
    internal static void Graph(EveFitInstancePlan instances, AdmittedEveNativeQuery query)
    {
        using var selections = new MemoryStream();
        using (var writer = new BinaryWriter(selections, Encoding.UTF8, true))
        {
            Text(writer, "native-selection"); Text(writer, "native-explicit-graph-v1");
            writer.Write(query.Selections.Count);
            foreach (var s in query.Selections) { Text(writer, s.SourceId); writer.Write(s.EffectId); }
        }
        Assert.Equal(StaticDataFixture.Hash(selections.ToArray()), query.SelectionSha256);
        using var graph = new MemoryStream();
        using (var w = new BinaryWriter(graph, Encoding.UTF8, true))
        {
            Text(w, "native-graph"); Text(w, query.RuleVersion); var b = instances.Binding;
            Text(w, b.Format); Text(w, b.SourceCommit); w.Write(b.BuildNumber);
            Text(w, b.OfficialArchiveSha256); Text(w, b.ManifestSha256);
            Text(w, instances.SubsetSha256); Text(w, instances.SourceManifestSha256);
            Text(w, instances.InputSha256); Text(w, query.SelectionSha256);
            w.Write(instances.Definitions.Count);
            foreach (var d in instances.Definitions)
            {
                w.Write(d.Record.Id); Number(w, d.DefaultValue); w.Write(d.Stackable);
                Integer(w, d.MinAttributeId); Integer(w, d.MaxAttributeId);
            }
            w.Write(instances.Instances.Count);
            foreach (var i in instances.Instances)
            {
                Text(w, i.Id); w.Write(i.Attributes.Count);
                foreach (var a in i.Attributes)
                { w.Write(a.Key); w.Write(BitConverter.DoubleToInt64Bits(a.Value.Value)); }
            }
            var edges = query.Expansions.SelectMany(e => e.Edges).ToArray(); w.Write(edges.Length);
            foreach (var e in edges)
            {
                Text(w, e.Id); Text(w, e.SourceId); w.Write(e.SourceAttribute);
                Text(w, e.TargetId); w.Write(e.TargetAttribute); w.Write(e.Operation);
                w.Write(e.PenaltyEligible); w.Write(e.EffectId); Text(w, e.PenaltyGroup);
                Formula(w, e.Formula as AttributeFormula);
            }
        }
        Assert.Equal(StaticDataFixture.Hash(graph.ToArray()), query.GraphSha256);
    }

    private static void Text(BinaryWriter w, string value)
    { var bytes = Encoding.UTF8.GetBytes(value); w.Write(bytes.Length); w.Write(bytes); }
    private static void Number(BinaryWriter w, double? value)
    { w.Write(value.HasValue); if (value.HasValue) w.Write(BitConverter.DoubleToInt64Bits(value.Value)); }
    private static void Integer(BinaryWriter w, int? value)
    { w.Write(value.HasValue); if (value.HasValue) w.Write(value.Value); }
    private static void Formula(BinaryWriter w, AttributeFormula? f)
    {
        w.Write(f is not null); if (f is null) return;
        w.Write((int)f.Operation); Number(w, f.Constant); w.Write(f.Reference.HasValue);
        if (f.Reference is { } r) { Text(w, r.Item); w.Write(r.Attribute); }
        w.Write(f.RequirePositive); w.Write(f.Arguments?.Count ?? 0);
        if (f.Arguments is { } args) foreach (var a in args) Formula(w, a);
    }
}
