using System.Text;
using System.Text.Json.Nodes;

namespace NEngine.Admission.EveStaticData;

public static class EveStaticDataAdmission
{
    public static EveStaticDataResult Compile(ReadOnlyMemory<byte> manifestJson,
        IReadOnlyList<EveStaticDataFile> files, EveStaticDataBinding expectedBinding)
    {
        try
        {
            var manifest = EveDataManifest.Read(manifestJson, files, expectedBinding);
            var merged = new SortedDictionary<(EveStaticTable, int), List<EveStaticRecordSource>>();
            var fileRows = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var duplicates = 0;
            // The manifest's original order, never path-hash order or the caller's DTO order.
            foreach (var file in manifest.Files)
            {
                if (manifest.Layout[file.Path] is not { } table) continue;
                var ids = new List<int>();
                fileRows.Add(file.Path, ids);
                using var reader = new StringReader(Decode(manifest.Bytes[file.Path], file.Path));
                string? line;
                var lineNumber = 0;
                while ((line = reader.ReadLine()) is not null)
                {
                    lineNumber++;
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var raw = EveDataJson.Parse(Encoding.UTF8.GetBytes(line), file.Path, lineNumber);
                    var r = new EveDataJson(raw, file.Path, lineNumber);
                    var id = r.Integer("_key");
                    ids.Add(id);
                    var source = new EveStaticRecordSource(file, lineNumber, line, raw);
                    if (merged.TryGetValue((table, id), out var existing))
                    {
                        if (!JsonNode.DeepEquals(JsonNode.Parse(existing[0].RawLine), JsonNode.Parse(line)))
                            new EveDataJson(raw, file.Path, lineNumber, id).Fail(EveStaticDataFailure.RecordConflict,
                                "_key", "Conflicting semantic record; both original sources retained in error.",
                                existing[0]);
                        existing.Add(source);
                        duplicates++;
                    }
                    else merged.Add((table, id), [source]);
                }
            }
            ValidateProvenance(manifest, fileRows);
            var records = merged.Select(pair => new EveStaticRecord(pair.Key.Item1, pair.Key.Item2,
                pair.Value.AsReadOnly())).ToList();
            var core = EveCoreMetadata.Compile(records);
            return new(new(expectedBinding, manifest.SubsetSha256, EveDataManifest.SourceManifest,
                manifest.Files.AsReadOnly(), records.AsReadOnly(), duplicates, core), null);
        }
        catch (EveDataException ex) { return new(null, ex.Error); }
    }

    private static string Decode(byte[] bytes, string path)
    {
        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException ex)
        { throw new EveDataException(new(EveStaticDataFailure.Json, path, 0, "utf8", null, ex.Message)); }
    }

    private static void ValidateProvenance(EveDataManifest m, Dictionary<string, List<int>> rows)
    {
        foreach (var file in m.Files)
        {
            if (m.Layout[file.Path] is not null) continue;
            var r = new EveDataJson(EveDataJson.Parse(m.Bytes[file.Path], file.Path), file.Path);
            var identity = r.Has("source") ? r.Child(r.Object("source"), "source") : r;
            var build = identity.Has("buildNumber") ? "buildNumber" : "build";
            var archive = new[] { "originalArchiveSha256", "archiveSha256", "sourceArchiveSha256", "sha256" }
                .FirstOrDefault(identity.Has);
            if (identity.Integer(build) != 3503375 || archive is null
                || identity.Text(archive) != EveDataManifest.Archive)
                identity.Fail(EveStaticDataFailure.Provenance, build,
                    "Provenance differs from fixed official declaration.");
            var prefix = file.Path[..(file.Path.LastIndexOf('/') + 1)];
            var siblings = m.Files.Where(f => f.Path.StartsWith(prefix, StringComparison.Ordinal)
                && m.Layout[f.Path] is not null).ToList();
            if (r.Has("tables"))
            {
                var tables = r.Object("tables");
                if (tables.EnumerateObject().Count() != siblings.Count)
                    r.Fail(EveStaticDataFailure.Provenance, "tables", "Provenance table set differs.");
                foreach (var sibling in siblings)
                {
                    var name = EveDataManifest.TableNames[(int)m.Layout[sibling.Path]!.Value];
                    var info = r.Child(tables, "tables");
                    var table = info.Child(info.Object(name), name);
                    if (table.Text("sha256") != sibling.Sha256 || table.Integer("records") != rows[sibling.Path].Count)
                        table.Fail(EveStaticDataFailure.Provenance, "sha256/records", "Provenance table differs.");
                }
            }
            else
            {
                if (siblings.Count != 1 || r.Text("sha256") != siblings[0].Sha256)
                    r.Fail(EveStaticDataFailure.Provenance, "sha256", "Attribute dependency provenance differs.");
                if (r.Has("table") && r.Text("table") != "dogmaAttributes")
                    r.Fail(EveStaticDataFailure.Provenance, "table", "Wrong attribute dependency table.");
                var ids = r.Required("ids");
                if (ids.ValueKind != System.Text.Json.JsonValueKind.Array)
                    r.Fail(EveStaticDataFailure.Schema, "ids", "Expected ID array.");
                var declared = new List<int>();
                foreach (var id in ids.EnumerateArray())
                {
                    if (id.ValueKind != System.Text.Json.JsonValueKind.Number || !id.TryGetInt32(out var n) || n < 0)
                        r.Fail(EveStaticDataFailure.Schema, "ids", "Expected nonnegative Int32 ID.");
                    declared.Add(id.GetInt32());
                }
                if (!declared.Order().SequenceEqual(rows[siblings[0].Path].Order()))
                    r.Fail(EveStaticDataFailure.Provenance, "ids", "Attribute dependency ID set differs.");
            }
        }
    }
}
