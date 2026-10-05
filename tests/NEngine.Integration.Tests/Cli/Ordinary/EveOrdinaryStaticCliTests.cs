using System.Text.Json.Nodes;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Files.Ordinary;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Ordinary;

[Collection("T119Files")]
public sealed class EveOrdinaryStaticCliTests
{
    [Theory]
    [InlineData("gun-missile")] [InlineData("missile-gun")]
    [InlineData("first-flight-later-final")] [InlineData("first-reload-later-final")]
    [InlineData("final56-skip-raw1")] [InlineData("final56-select-raw2")]
    public async Task Two_real_commands_keep_six_frozen_outcomes_full_sources_and_exact_host_bytes(string id)
    {
        var c = MixedTailCases.All.Single(c => c.Id == id);
        var input = MixedTailCases.Input(c);
        var relative = "observations/cases/" + id + "/";
        Assert.Equal(File.ReadAllBytes(Path.Combine(MixedTailBundle.DirectoryPath, relative, "input.json")), input);
        var observed = MixedTailBundle.Read(relative + "observed.json");
        var data = MixedTailCases.Files(c, []);
        Assert.Equal(data.ManifestBytes,
            File.ReadAllBytes(Path.Combine(MixedTailBundle.DirectoryPath, relative, "manifest.json")));
        foreach (var (path, bytes) in data.Content)
            Assert.Equal(bytes,
                File.ReadAllBytes(Path.Combine(MixedTailBundle.DirectoryPath, relative, "files", path)));
        StaticAttributeQuery[] users = [new("ship", 49), new("ship", 48)];
        using var files = OrdinaryFileChecks.Create(data, input, users);
        var run = OrdinaryFileChecks.Check(data, input, users, files);
        foreach (var explain in new[] { false, true })
        {
            var q = explain ? run.Explanation.Qualification! : run.Value.Qualification!;
            var graph = explain ? run.Explanation.GraphAdmission! : run.Value.GraphAdmission!;
            var replay = explain ? run.Explanation.Explanation : null;
            Assert.Equal(5, (int)q.Scope);
            WeaponTailAssertions.Outcome(observed, q, 5);
            WeaponTailHostLayout.Actual(q, observed["Analysis"]);
            FinalWeaponAssertions.Sources(q, graph.Query!, observed["Analysis"], replay);
            if (id.StartsWith("first-", StringComparison.Ordinal))
            {
                Assert.Equal(EveNativeStaticState.QualificationRejected, run.Value.State);
                Assert.Single(q.CompletedWeaponChecks); Assert.Empty(q.CompletedWeaponTails);
                Assert.DoesNotContain(q.Reads, r => r.Key.Item is "module.z.gun.20" or "charge.z.gun.20"
                    && r.Key.Attribute is 114 or 116 or 117 or 118 or 51);
                Assert.Empty(run.Value.Evaluation!.CompletedRootIndices);
                Assert.Empty(run.Explanation.Explanation!.Reads);
                Assert.Equal(id == "first-reload-later-final", q.Failure!.ReloadContext is not null);
            }
            else
            {
                var request = JsonNode.Parse(input)!;
                Assert.Equal(request["items"]!.AsArray().Select(i => i!["id"]!.GetValue<string>()),
                    q.CompletedWeaponTails.Select(t => t.Installation.InstanceId));
                Assert.Equal(2, run.Value.Evaluation!.CompletedRootIndices.Count);
            }
            if (id == "final56-skip-raw1")
            {
                Assert.Null(q.CompletedWeaponTails[0].Reload);
                Assert.Equal("ONE_CHARGE_PER_ACTIVATION_REQUIRED", q.CompletedWeaponTails[0].Reason);
                var absent = q.Plan.TailPlan!.Pairs[0].Roots.Skip(1).Select(r => r.Root.Key).ToArray();
                Assert.DoesNotContain(q.Reads, r => absent.Contains(r.Key));
                if (replay is not null)
                {
                    Assert.DoesNotContain(replay.Slots, s => absent.Contains(s.Key));
                    Assert.DoesNotContain(replay.Events, e => absent.Contains(e.Key));
                }
            }
            if (id == "final56-select-raw2")
                Assert.Equal(200, q.CompletedWeaponTails[0].Reload!.Projection!.MagazineCharges);
            var before = files.Snapshot();
            var actual = await FileFixture.Process(OrdinaryFileChecks.Arguments(files, explain));
            OrdinaryFileChecks.CheckBytes(actual.ExitCode, actual.Output, run, explain);
            Assert.Equal(id.StartsWith("first-", StringComparison.Ordinal) ? 1 : 0, actual.ExitCode);
            files.Unchanged(before);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Shared_argument_parser_preserves_each_error_and_all_five_required_options(bool explain)
    {
        var command = explain ? "native-static-ordinary-explain" : "native-static-ordinary";
        var cases = new[]
        {
            (new[] { command, "--unknown", "path" }, "--unknown", "Unknown option."),
            (new[] { command, "--binding", "" }, "--binding", "Missing explicit path."),
            (new[] { command, "--binding" }, "--binding", "Missing explicit path."),
            (new[] { command, "--binding", "--request" }, "--binding", "Missing explicit path.")
        };
        foreach (var (args, field, detail) in cases)
        {
            var result = await FileFixture.Process(args);
            Assert.Equal(2, result.ExitCode);
            Assert.Equal(EveNativeStaticFiles.RejectArguments(field, detail).Output, result.Output);
        }
        string[] complete = [command, "--manifest", "m", "--data-root", "d", "--binding", "b",
            "--request", "r", "--queries", "q"];
        foreach (var index in new[] { 1, 3, 5, 7, 9 })
        {
            var missing = await FileFixture.Process(complete.Where((_, i) => i != index && i != index + 1).ToArray());
            Assert.Equal(2, missing.ExitCode);
            Assert.Equal(EveNativeStaticFiles.RejectArguments(complete[index], "Missing required option.").Output,
                missing.Output);
            var duplicate = await FileFixture.Process(complete.Concat([complete[index], "again"]).ToArray());
            Assert.Equal(2, duplicate.ExitCode);
            Assert.Equal(EveNativeStaticFiles.RejectArguments(complete[index], "Duplicate option.").Output,
                duplicate.Output);
        }
    }

    [Fact]
    public async Task Unknown_command_names_all_supported_commands()
    {
        var result = await FileFixture.Process("unknown"); Assert.Equal(2, result.ExitCode);
        Assert.Equal(EveNativeStaticFiles.RejectArguments("command",
            "Expected native-static, native-static-explain, native-static-ordinary, "
            + "native-static-ordinary-explain or foundation-demo.").Output, result.Output);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Real_queries_only_command_rejects_selections_before_invalid_request(bool explain)
    {
        using var files = OrdinaryFileChecks.Create(InstanceFixture.Control(), [], []);
        FileFixture.Text(files.QueriesPath, "{\"selections\":[],\"queries\":[]}");
        var before = files.Snapshot();
        var actual = await FileFixture.Process(OrdinaryFileChecks.Arguments(files, explain));
        var host = OrdinaryFileChecks.ErrorParity(files, 2, "Protocol", "Schema", legacy: false);
        Assert.Equal(2, actual.ExitCode); Assert.Equal(host.Output, actual.Output);
        using var json = System.Text.Json.JsonDocument.Parse(actual.Output);
        Assert.Equal("$.selections", json.RootElement.GetProperty("error").GetProperty("field").GetString());
        files.Unchanged(before);
    }
}
