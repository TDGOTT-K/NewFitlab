using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.Static.Files;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary;

[Collection("T119Files")]
public sealed class OrdinarySharedBoundaryTests(FileControlFixture fixture)
{
    [Theory]
    [InlineData("format", "123")] [InlineData("sourceCommit", "null")]
    [InlineData("buildNumber", "\"3503375\"")] [InlineData("buildNumber", "2147483648")]
    [InlineData("officialArchiveSha256", "[]")] [InlineData("manifestSha256", "false")]
    public void All_binding_members_stay_independent_required_unique_and_strict(string field, string literal)
    {
        using var files = OrdinaryFileChecks.Create(fixture.Data, [], []);
        var valid = JsonNode.Parse(File.ReadAllBytes(files.BindingPath))!.AsObject();
        var node = valid.DeepClone().AsObject(); node[field] = JsonNode.Parse(literal);
        Reject(node.ToJsonString(), "Schema");
        Assert.True(node.Remove(field)); Reject(node.ToJsonString(), "Schema");
        Reject(valid.ToJsonString()[..^1] + ",\"" + field + "\":" + valid[field]!.ToJsonString() + "}",
            "DuplicateField");

        void Reject(string text, string category)
        {
            FileFixture.Text(files.BindingPath, text);
            var result = OrdinaryFileChecks.ErrorParity(files, 2, "Protocol", category);
            using var doc = JsonDocument.Parse(result.Output);
            Assert.Equal("$." + field, doc.RootElement.GetProperty("error").GetProperty("field").GetString());
        }
    }

    [Theory]
    [InlineData("/absolute/file")] [InlineData("../escape")] [InlineData("a/../escape")]
    [InlineData("C:/absolute/file")] [InlineData("C:drive-relative")] [InlineData("a/file:stream")]
    [InlineData("a\\file")] [InlineData("")] [InlineData("a//file")] [InlineData("./file")]
    [InlineData("a/./file")] [InlineData("a./file")] [InlineData("a /file")]
    [InlineData("a/file.")] [InlineData("a/file ")] [InlineData("CON.json")]
    [InlineData("a/NUL")] [InlineData("a/LPT1.txt")] [InlineData("a/*")]
    public void Both_modes_keep_original_relative_path_ads_and_device_alias_rejections(string path)
    {
        using var files = OrdinaryFileChecks.Create(fixture.Data, [], []);
        var manifest = JsonNode.Parse(fixture.Data.ManifestBytes)!; manifest["files"]![0]!["path"] = path;
        File.WriteAllBytes(files.ManifestPath, InstanceFixture.Bytes(manifest));
        var result = OrdinaryFileChecks.ErrorParity(files, 3, "File", "Path");
        using var doc = JsonDocument.Parse(result.Output);
        Assert.Equal(path, doc.RootElement.GetProperty("error").GetProperty("path").GetString());
    }

    [Theory]
    [InlineData("{}")] [InlineData("{\"files\":[null]}")]
    [InlineData("{\"files\":[{}]}")] [InlineData("{\"files\":[{\"path\":0}]}")]
    public void Manifest_path_extraction_reuses_original_strict_schema(string text)
    {
        using var files = OrdinaryFileChecks.Create(fixture.Data, [], []);
        FileFixture.Text(files.ManifestPath, text); OrdinaryFileChecks.ErrorParity(files, 2, "Protocol", "Schema");
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void Missing_local_file_and_missing_explicit_path_remain_distinct_at_each_position(int index)
    {
        using var files = OrdinaryFileChecks.Create(fixture.Data, [], []);
        var paths = new[] { files.ManifestPath, files.DataRoot, files.BindingPath,
            files.RequestPath, files.QueriesPath };
        var names = new[] { "manifest", "data-root", "binding", "request", "queries" }; paths[index] = " ";
        foreach (var explain in new[] { false, true })
        {
            var result = Run(explain);
            Assert.Equal(2, result.ExitCode);
            Assert.Equal(EveNativeStaticFiles.RejectArguments(names[index], "Required explicit path.").Output,
                result.Output);
        }
        paths[index] = Path.Combine(files.DirectoryPath, "missing");
        foreach (var explain in new[] { false, true })
        {
            using var doc = FileFixture.Error(Run(explain), 3, "File", "Io");
            Assert.Equal(paths[index], doc.RootElement.GetProperty("error").GetProperty("path").GetString());
        }
        EveNativeStaticFileResult Run(bool explain) => explain
            ? EveNativeStaticFiles.ExplainOrdinaryInitialEvaluation(paths[0], paths[1], paths[2], paths[3], paths[4])
            : EveNativeStaticFiles.RunOrdinary(paths[0], paths[1], paths[2], paths[3], paths[4]);
    }
}
