using System.Text.Json.Nodes;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;

public sealed class EmptyDroneResourceHostTests
{
    [Theory]
    [InlineData("gun-missile")] [InlineData("missile-gun")]
    [InlineData("final56-skip-raw1")] [InlineData("final56-select-raw2")]
    [InlineData("first-flight-later-final")] [InlineData("first-reload-later-final")]
    public void Real_default_modes_preserve_frozen_tails_and_full_resources(string id)
    {
        var c = MixedTailCases.All.Single(c => c.Id == id);
        var files = MixedTailCases.Files(c, []); var input = MixedTailCases.Input(c);
        var relative = "observations/cases/" + id + "/";
        Assert.Equal(input, File.ReadAllBytes(Path.Combine(MixedTailBundle.DirectoryPath, relative, "input.json")));
        Assert.Equal(files.ManifestBytes,
            File.ReadAllBytes(Path.Combine(MixedTailBundle.DirectoryPath, relative, "manifest.json")));
        foreach (var (path, bytes) in files.Content)
            Assert.Equal(bytes,
                File.ReadAllBytes(Path.Combine(MixedTailBundle.DirectoryPath, relative, "files", path)));
        using var fixture = new WeaponFixture(files, input);
        var expected = MixedTailBundle.Read(relative + "observed.json");
        var run = EmptyDroneHostChecks.Run(new(fixture.Data), input);
        foreach (var (result, query, replay) in new[]
        {
            (run.Value.Qualification!, run.Value.GraphAdmission!.Query!,
                (NEngine.Admission.NativeFitting.EveNativeQueryExplanation?)null),
            (run.Explanation.Qualification!, run.Explanation.GraphAdmission!.Query!, run.Explanation.Explanation),
        })
        {
            WeaponTailAssertions.Outcome(expected, result, 6);
            WeaponTailHostLayout.Actual(result, expected["Analysis"]);
            FinalWeaponAssertions.Sources(result, query, expected["Analysis"], replay);
            if (!result.IsComplete)
            {
                Assert.Equal(5, result.Resources.Count);
                Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 352 or 283 or 1271);
                if (replay is not null)
                    Assert.DoesNotContain(replay.Slots, s => s.Key.Attribute is 352 or 283 or 1271);
                continue;
            }
            EmptyDroneHostChecks.Resources(expected["Analysis"]!["Resources"]!, result);
            var skipped = id == "final56-skip-raw1" ? 3 : 0;
            EmptyDroneHostChecks.Suffix(result, skipped);
            Assert.Equal(result.Plan.RootPlan.Roots.Count - skipped, result.Reads.Count);
            Assert.Equal(new[] { "cpu", "powergrid", "calibration", "droneBay", "droneBandwidth",
                "activeDrones", "launcherHardpoints", "turretHardpoints" }, result.Resources.Select(r => r.Id));
            if (skipped == 0) continue;
            var absent = result.Plan.TailPlan!.Pairs[0].Roots.Skip(1).Select(r => r.Root.Key).ToArray();
            Assert.DoesNotContain(result.Reads, r => absent.Contains(r.Key));
            if (replay is not null)
            {
                Assert.DoesNotContain(replay.Slots, s => absent.Contains(s.Key));
                Assert.DoesNotContain(replay.Events, e => absent.Contains(e.Key));
                Assert.All(result.Reads.TakeLast(3), r => Assert.Contains(replay.Events, e => e.Key == r.Key));
            }
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Zero_pairs_and_no_modules_still_consume_three_resources(bool noModules)
    {
        var files = EmptyDroneFixture.Files("nonzero", []);
        var request = JsonNode.Parse(MixedTailCases.Input(new("empty")))!.AsObject();
        if (noModules) request["items"] = new JsonArray();
        else foreach (var item in request["items"]!.AsArray()) item!["chargeTypeId"] = null;
        var input = InstanceFixture.Bytes(request);
        using var fixture = new WeaponFixture(files, input);
        var run = EmptyDroneHostChecks.Run(new(fixture.Data), input);
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            Assert.True(result.IsComplete); Assert.True(result.PermitsUserReads);
            Assert.Empty(result.CompletedWeaponChecks); Assert.Empty(result.CompletedMissileFlights);
            Assert.Empty(result.CompletedWeaponTails); Assert.Empty(result.Plan.RootPlan.ReloadSpans);
            Assert.Equal(result.Plan.RootPlan.Roots.Count, result.Reads.Count);
            Assert.All(result.Reads, r => Assert.Null(r.PlanOrdinal));
            EmptyDroneHostChecks.Suffix(result);
            Assert.Equal(result.Plan.GroupPlan!.Hardpoints.Count + 6, result.Resources.Count);
        }
    }
}
