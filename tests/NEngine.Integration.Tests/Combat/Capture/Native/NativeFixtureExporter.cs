using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Integration.Tests.Combat.Capture.Native;

// Dedicated fixture tool. The launcher compiles these two sources separately; no product dependency.
internal static class NativeFixtureExporter
{
#if FROZEN_GRAPH_EXPORT_TOOL
    public static int Main(string[] args) => Export(args);
#endif

    private static int Export(string[] args)
    {
        var source = new NativeFixtureSource(args[1]);
        var destination = Path.GetFullPath(args[2]);
        source.Tables("eve-static-3503375");
        if (args[0] == "inventory")
        {
            source.Tables("carrier-static-3503375");
            source.Tables("static-skills-3503375-v1");
            Wire.Write(Path.Combine(destination, "source-inventory.json"), new
            {
                sourceCommit = NativeFixtureSource.Commit, sources = source.Receipts,
                source.DuplicateRecords, exportedGraphs = 0,
            });
            Console.WriteLine("Verified three fixed data subsets; graphs not exported.");
            return 0;
        }
        if (args[0] != "export") throw new ArgumentException("Use inventory or export.");
        source.Attributes("dogma-bounds-3503375");
        source.Attributes("online-limit-3503375");
        source.Tables("carrier-static-3503375");
        source.Tables("static-skills-3503375-v1");
        var work = Path.Combine(destination, ".native-work", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var store = NativeFixtureStore.Create(source, work);
        var cases = new List<object>();
        foreach (var family in new[] { "rifter", "caracal-heavy" })
        {
            var example = source.Read("examples/eve/" + family + ".json");
            var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(example));
            foreach (var allSkills in new[] { false, true })
            {
                var id = family + (allSkills ? "-all-skills" : "-example-skills");
                var input = allSkills ? request with { Skills = source.AllSkills() } : request;
                Wire.Write(Path.Combine(destination, id + ".request.json"), input);
                var compiled = new EveFitting(store).Compile(input);
                var snapshot = compiled.ExportGraph();
                _ = snapshot.EvaluateBase(snapshot.Source);
                var filename = id + ".snapshot.json";
                Wire.Write(Path.Combine(destination, filename), snapshot);
                cases.Add(new
                {
                    id, scope = "Pinned native static fitting; original example or all published skills at level 5.",
                    snapshot = filename, snapshotSha256 = SdeCompiler.FileHash(Path.Combine(destination, filename)),
                    indexSha256 = snapshot.Source.IndexSha256, subsetArchiveSha256 = snapshot.Source.ArchiveSha256,
                    inputHash = Wire.Hash(input), snapshot.GraphHash, snapshot.BaseTracesHash,
                    requestedRoots = snapshot.EvaluationKeys.Count,
                });
                Console.WriteLine(id + ": " + snapshot.EvaluationKeys.Count + " fixed roots.");
            }
        }
        Wire.Write(Path.Combine(destination, "native-graphs.json"), new
        {
            schema = 1, sourceCommit = NativeFixtureSource.Commit, verification = "native",
            buildNumber = 3503375, originalOfficialArchiveSha256 = NativeFixtureSource.Archive,
            sources = source.Receipts.FindAll(s => s.Path.StartsWith("tests/fixtures/", StringComparison.Ordinal)),
            cases,
        });
        return 0;
    }
}

/// <summary>Imports the merged exact-record SDE subset into a fresh store; shared by the fixture tools.</summary>
internal static class NativeFixtureStore
{
    internal static SdeStore Create(NativeFixtureSource source, string work)
    {
        var archive = Path.Combine(work, "fixture.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            foreach (var (table, lines) in source.OrderedTables())
            {
                var entry = zip.CreateEntry(table + ".jsonl");
                entry.LastWriteTime = new DateTimeOffset(2026, 9, 10, 11, 9, 4, TimeSpan.Zero);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                foreach (var line in lines) writer.WriteLine(line);
            }
        long expanded;
        int count;
        using (var zip = ZipFile.OpenRead(archive))
        {
            expanded = zip.Entries.Sum(e => e.Length);
            count = zip.Entries.Count;
        }
        var input = new SdeSourceLock
        {
            Dataset = "eve-online-sde", BuildNumber = 3503375, ReleaseDate = "2026-09-10T11:09:04Z",
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/exact-record-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = count, ExpandedBytes = expanded,
            Sha256Provenance = "Derived exact-record subset; original archive identity is in native-graphs.json.",
        };
        var directory = Path.Combine(work, "data");
        SdeCompiler.Import(archive, input, directory);
        return new(directory);
    }
}
