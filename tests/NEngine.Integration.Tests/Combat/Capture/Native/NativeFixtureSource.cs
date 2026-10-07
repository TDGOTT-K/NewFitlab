using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Core.Data;

namespace NEngine.Integration.Tests.Combat.Capture.Native;

internal sealed class NativeFixtureSource(string repository)
{
    internal const string Commit = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8";
    internal const string Archive = "ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2";
    private readonly Dictionary<string, SortedDictionary<int, string>> rows = [];
    private readonly Dictionary<(string Table, int Id), string> origins = [];
    internal List<FrozenSourceReceipt> Receipts { get; } = [];
    internal int DuplicateRecords { get; private set; }

    internal byte[] Read(string path)
    {
        var bytes = Git("show", Commit + ":" + path);
        var blob = Encoding.UTF8.GetString(Git("rev-parse", Commit + ":" + path)).Trim();
        Receipts.Add(new(path, bytes.Length, Hash(bytes), blob));
        return bytes;
    }

    internal void Tables(string name)
    {
        var directory = "tests/fixtures/" + name + "/";
        var provenance = JsonNode.Parse(Read(directory + "provenance.json"))!;
        CheckIdentity(provenance);
        foreach (var table in provenance["tables"]!.AsObject())
        {
            var path = directory + table.Key + ".jsonl";
            var bytes = Read(path);
            if (Hash(bytes) != table.Value!["sha256"]!.GetValue<string>())
                throw new InvalidOperationException("Frozen table hash differs from provenance: " + path);
            var lines = Lines(bytes);
            if (lines.Length != table.Value["records"]!.GetValue<int>())
                throw new InvalidOperationException("Frozen record count differs from provenance: " + path);
            Merge(table.Key, lines, path);
        }
    }

    internal void Attributes(string name)
    {
        var directory = "tests/fixtures/" + name + "/";
        var provenance = JsonNode.Parse(Read(directory + "provenance.json"))!;
        CheckIdentity(provenance);
        var path = directory + "attributes.jsonl";
        var bytes = Read(path);
        if (Hash(bytes) != provenance["sha256"]!.GetValue<string>())
            throw new InvalidOperationException("Frozen dependency hash differs from provenance: " + path);
        Merge("dogmaAttributes", Lines(bytes), path);
    }

    internal IEnumerable<(string Table, IEnumerable<string> Lines)> OrderedTables()
    {
        foreach (var table in SdeCompiler.Tables) yield return (table, rows[table].Values);
    }

    internal Dictionary<int, int> AllSkills()
    {
        var path = "tests/fixtures/static-skills-3503375-v1/provenance.json";
        var input = JsonNode.Parse(Git("show", Commit + ":" + path))!;
        var result = new Dictionary<int, int>();
        foreach (var skill in input["publishedSkills"]!.AsArray()) result.Add(skill!.GetValue<int>(), 5);
        if (result.Count != 511) throw new InvalidOperationException("Pinned published skill set changed.");
        return result;
    }

    private void Merge(string table, IEnumerable<string> lines, string origin)
    {
        if (!rows.TryGetValue(table, out var records)) rows.Add(table, records = []);
        foreach (var line in lines)
        {
            var node = JsonNode.Parse(line)!;
            var id = node["_key"]!.GetValue<int>();
            if (records.TryGetValue(id, out var existing))
            {
                if (!JsonNode.DeepEquals(JsonNode.Parse(existing), node))
                    throw new InvalidOperationException($"Conflicting exact record {table}/{id}: "
                        + origins[(table, id)] + " versus " + origin);
                DuplicateRecords++;
            }
            else
            {
                records.Add(id, line);
                origins.Add((table, id), origin);
            }
        }
    }

    private static void CheckIdentity(JsonNode provenance)
    {
        var identity = provenance["source"] ?? provenance;
        var build = identity["buildNumber"] ?? identity["build"];
        var archive = identity["originalArchiveSha256"] ?? identity["archiveSha256"]
            ?? identity["sourceArchiveSha256"] ?? identity["sha256"];
        if (build?.GetValue<int>() != 3503375 || archive?.GetValue<string>() != Archive)
            throw new InvalidOperationException("Fixture is not bound to the pinned official archive.");
    }

    private static string[] Lines(byte[] bytes) => Encoding.UTF8.GetString(bytes)
        .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private byte[] Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
        };
        foreach (var argument in new[] { "-c", "safe.directory=" + repository, "-C", repository })
            start.ArgumentList.Add(argument);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var output = new MemoryStream();
        process.StandardOutput.BaseStream.CopyTo(output);
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException("Frozen Git read failed.");
        return output.ToArray();
    }
}

internal sealed record FrozenSourceReceipt(string Path, int Bytes, string Sha256, string GitBlob);
