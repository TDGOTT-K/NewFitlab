using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Check;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class WarpProvenanceTests
{
    private static string Root => Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
    private const string Refs = "cases/ref/legacy/warp-travel/";
    private const string Evidence = "cases/ref/legacy/combat-raw/";
    private const string Config = "tools/capture/combat/warp_travel_scenarios.json";

    public static IEnumerable<object[]> Mutations()
    {
        foreach (var id in new[] { "local-endpoint", "cancel", "low-capacitor", "admission", "disruption-entry" })
            foreach (var change in new[] { "sde", "sde-lock", "dll", "adapter", "tool", "version", "data", "config",
                "config-missing", "input", "setup", "observation", "event", "policy", "raw-hash", "raw-missing",
                "raw-mismatched" })
                yield return ["warp-audit-" + id, change];
    }

    [Fact]
    public void Five_audits_are_bound_but_only_local_endpoint_is_counted()
    {
        CombatProvenance.ValidateWarpAudits(Root);
        var verdict = Assert.Single(WarpCases.Run(Root, null,
            new(Shared.Data, CaseFiles.ReadTolerance(Root), [])));
        Assert.Equal(WarpCases.Id, verdict.Id);
        Assert.Equal("pass", verdict.Verdict);
        Assert.Empty(WarpCases.Run(Root, "warp-audit-cancel", null!));
    }

    [Theory, MemberData(nameof(Mutations))]
    public void Invalid_evidence_fails_before_runtime_or_numeric_comparison(string id, string change)
    {
        var temp = Directory.CreateTempSubdirectory("warp-provenance-").FullName;
        try
        {
            foreach (var file in Directory.GetFiles(Path.Combine(Root, Refs), "*", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(Path.Combine(Root, Evidence), "warp-audit-*.json"))
                .Append(Path.Combine(Root, Config)).Append(Path.Combine(Root, "data/source-lock.json")))
            {
                var target = Path.Combine(temp, Path.GetRelativePath(Root, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
            var path = Path.Combine(temp, Refs, id + ".json");
            var reference = JsonNode.Parse(File.ReadAllText(path))!;
            var evidencePath = Path.Combine(temp, Evidence, id + ".json");
            var evidence = JsonNode.Parse(File.ReadAllText(evidencePath))!;
            switch (change)
            {
                case "sde": reference["generator"]!["sourceSha256"] = new string('0', 64); break;
                case "sde-lock":
                    var source = JsonNode.Parse(File.ReadAllText(Path.Combine(temp, "data/source-lock.json")))!;
                    source["sha256"] = new string('0', 64);
                    File.WriteAllText(Path.Combine(temp, "data/source-lock.json"), source.ToJsonString()); break;
                case "dll": reference["generator"]!["coreDllSha256"] = new string('0', 64); break;
                case "adapter": reference["generator"]!["adapter"] = "other.cs"; break;
                case "tool": reference["generator"]!["tool"] = "other"; break;
                case "version": reference["generator"]!["version"] = "other"; break;
                case "data": reference["generator"]!["data"] = "other"; break;
                case "config":
                    var configs = JsonNode.Parse(File.ReadAllText(Path.Combine(temp, Config)))!.AsArray();
                    configs.Single(c => c!["id"]!.GetValue<string>() == id)!["warpEntry"]!["speedFraction"] = 0.5;
                    File.WriteAllText(Path.Combine(temp, Config), configs.ToJsonString()); break;
                case "config-missing":
                    var missing = JsonNode.Parse(File.ReadAllText(Path.Combine(temp, Config)))!.AsArray();
                    missing.Remove(missing.Single(c => c!["id"]!.GetValue<string>() == id));
                    File.WriteAllText(Path.Combine(temp, Config), missing.ToJsonString()); break;
                case "input": evidence["request"]!["participants"]![0]!["capacitorFraction"] = 0.5; break;
                case "setup": evidence["setup"]!["commands"]![0]!["timeUs"] = 1; break;
                case "observation": reference["snapshots"]![0]!["ships"]![0]!["capacitor"] = -1; break;
                case "event": reference["events"]![0]!["timeUs"] = -1; break;
                case "policy": reference["policy"]!["speedFraction"] = 0.5; break;
                case "raw-hash": reference["rawSha256"] = new string('0', 64); break;
                case "raw-missing": File.Delete(Path.Combine(temp, Refs, "raw", id + ".json.gz")); break;
                case "raw-mismatched":
                    File.Copy(Path.Combine(Root, Refs, "raw/warp-audit-cancel.json.gz"),
                        Path.Combine(temp, Refs, "raw", id + ".json.gz"), true);
                    if (id == "warp-audit-cancel")
                        File.Copy(Path.Combine(Root, Refs, "raw/warp-audit-admission.json.gz"),
                            Path.Combine(temp, Refs, "raw", id + ".json.gz"), true);
                    break;
            }
            File.WriteAllText(path, reference.ToJsonString());
            File.WriteAllText(evidencePath, evidence.ToJsonString());
            // Null comparer discriminates provenance rejection from both simulation and JudgeStats.
            if (change == "raw-missing")
                Assert.Throws<FileNotFoundException>(() => WarpCases.Run(temp, WarpCases.Id, null!).ToArray());
            else
            {
                var error = Assert.Throws<InvalidDataException>(() =>
                    WarpCases.Run(temp, WarpCases.Id, null!).ToArray());
                // A changed pinned lock rejects the first audit; all other failures must identify the changed audit.
                if (change != "sde-lock") Assert.Contains(id, error.Message, StringComparison.Ordinal);
            }
        }
        finally { Directory.Delete(temp, true); }
    }
}
