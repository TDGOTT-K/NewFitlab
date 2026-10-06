using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace NEngine.Admission.EveStaticData;

internal sealed class EveDataManifest
{
    internal const string Format = "eve-static-data-subset-v1";
    internal const string Commit = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8";
    internal const string Archive = "ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2";
    internal const string SourceManifest = "a02b4ecad466e3e80e7f40ab7d7e8474c55a508b5be21757fa34a8bf739310a6";
    internal static readonly string[] TableNames =
    [
        "types", "typeDogma", "dogmaAttributes", "dogmaEffects", "dogmaUnits", "groups", "categories",
        "typeBonus", "metaGroups", "fighterAbilities", "fighterAbilitiesByType", "dynamicItemAttributes",
    ];
    internal List<EveStaticFileIdentity> Files { get; } = [];
    internal Dictionary<string, byte[]> Bytes { get; } = new(StringComparer.Ordinal);
    internal Dictionary<string, EveStaticTable?> Layout { get; } = FixedLayout();
    internal string SubsetSha256 { get; private set; } = "";

    internal static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    internal static string Blob(ReadOnlySpan<byte> bytes)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.ASCII.GetBytes("blob " + bytes.Length.ToString(CultureInfo.InvariantCulture) + "\0"));
        hash.AppendData(bytes);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
    internal static string Subset(IEnumerable<EveStaticFileIdentity> files)
    {
        var text = new StringBuilder();
        foreach (var file in files.OrderBy(f => f.Path, StringComparer.Ordinal))
            text.Append(file.Path).Append('\0').Append(file.Bytes.ToString(CultureInfo.InvariantCulture))
                .Append('\0').Append(file.Sha256).Append('\n');
        return Hash(Encoding.UTF8.GetBytes(text.ToString()));
    }

    internal static EveDataManifest Read(ReadOnlyMemory<byte> json, IReadOnlyList<EveStaticDataFile> files,
        EveStaticDataBinding expected)
    {
        var r = new EveDataJson(EveDataJson.Parse(json, "manifest.json"), "manifest.json");
        if (Hash(json.Span) != expected.ManifestSha256 || r.Text("format") != expected.Format
            || expected.Format != Format || r.Text("sourceCommit") != expected.SourceCommit
            || expected.SourceCommit != Commit || r.Integer("buildNumber") != expected.BuildNumber
            || expected.BuildNumber != 3503375 || r.Text("officialArchiveSha256") != expected.OfficialArchiveSha256
            || expected.OfficialArchiveSha256 != Archive || r.Text("sourceManifestSha256") != SourceManifest)
            r.Fail(EveStaticDataFailure.Identity, "binding", "Manifest or expected fixed identity differs.");
        var result = new EveDataManifest();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in r.Array("files", true))
        {
            var path = f.Text("path");
            if (!result.Layout.ContainsKey(path) || !seen.Add(path))
                f.Fail(EveStaticDataFailure.FileSet, "path", "Unknown or duplicate fixed source path.");
            result.Files.Add(new(path, f.Integer("bytes"), f.Text("sha256"), f.Text("gitBlob")));
        }
        if (seen.Count != result.Layout.Count || files.Count != seen.Count)
            r.Fail(EveStaticDataFailure.FileSet, "files", "The complete 31-file set is required.");
        foreach (var file in files)
        {
            if (file is null || !seen.Contains(file.Path) || result.Bytes.ContainsKey(file.Path))
                r.Fail(EveStaticDataFailure.FileSet, "files", "Unknown or duplicate supplied source path.");
            result.Bytes.Add(file.Path, file.Bytes.ToArray());
        }
        foreach (var file in result.Files)
        {
            var bytes = result.Bytes[file.Path];
            if (bytes.Length != file.Bytes || Hash(bytes) != file.Sha256 || Blob(bytes) != file.GitBlob)
                new EveDataJson(default, file.Path).Fail(EveStaticDataFailure.FileIntegrity, "bytes/sha256/gitBlob",
                    "Supplied original bytes differ from the manifest.");
        }
        result.SubsetSha256 = Subset(result.Files);
        if (result.SubsetSha256 != r.Text("subsetSha256"))
            r.Fail(EveStaticDataFailure.Identity, "subsetSha256", "Independent subset identity differs.");
        return result;
    }

    private static Dictionary<string, EveStaticTable?> FixedLayout()
    {
        var result = new Dictionary<string, EveStaticTable?>(StringComparer.Ordinal);
        void Family(string family, params int[] tables)
        {
            var prefix = "tests/fixtures/" + family + "/";
            result.Add(prefix + "provenance.json", null);
            foreach (var table in tables) result.Add(prefix + TableNames[table] + ".jsonl", (EveStaticTable)table);
        }
        Family("eve-static-3503375", 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11);
        Family("carrier-static-3503375", 0, 1, 5, 2, 3);
        Family("static-skills-3503375-v1", 0, 1, 5, 6, 3, 2, 4);
        foreach (var family in new[] { "dogma-bounds-3503375", "online-limit-3503375" })
        {
            var prefix = "tests/fixtures/" + family + "/";
            result.Add(prefix + "provenance.json", null);
            result.Add(prefix + "attributes.jsonl", EveStaticTable.DogmaAttributes);
        }
        return result;
    }
}
