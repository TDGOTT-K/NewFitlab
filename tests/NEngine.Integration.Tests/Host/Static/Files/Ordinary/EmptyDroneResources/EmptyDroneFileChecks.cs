using System.Text.Json;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary.EmptyDroneResources;

internal static class EmptyDroneFileChecks
{
    internal static (StaticDataFixture Files, byte[] Input) Input(string name)
    {
        var mixed = MixedTailCases.All.Single(c => c.Id == (name == "skip" ? "final56-skip-raw1"
            : name == "tail" ? "first-reload-later-final" : "gun-missile"));
        return (EmptyDroneFixture.Files(name, [], mixed), MixedTailCases.Input(mixed));
    }

    internal static OutputRun Semantics(StaticDataFixture data, byte[] input, string name)
    {
        var run = EmptyDroneHostChecks.Run(new(data.Admit()), input);
        foreach (var result in new[] { run.Value.Qualification!, run.Explanation.Qualification! })
        {
            Assert.Equal(5, (int)result.Scope);
            if (name is "natural" or "skip")
            {
                var id = name == "skip" ? "final56-skip-raw1" : "gun-missile";
                var frozen = MixedTailBundle.Read("observations/cases/" + id + "/observed.json");
                WeaponTailAssertions.Outcome(frozen, result, 5);
                EmptyDroneHostChecks.Resources(frozen["Analysis"]!["Resources"]!, result);
                EmptyDroneHostChecks.Suffix(result, name == "skip" ? 3 : 0);
            }
            else
            {
                Assert.False(result.PermitsUserReads);
                Assert.Equal(name == "tail" ? "EVE_RELOAD_VOLUME" : name == "count-negative"
                    ? "EVE_DRONE_COUNT" : "EVE_DRONE_VALUE", result.Failure!.Code);
                Assert.Null(result.Failure.Details); Assert.Null(result.Failure.Issues);
                Assert.Null(result.Failure.Attempt); Assert.Null(result.Failure.ReadIndex);
                Assert.Equal(name == "bandwidth-negative" ? 6 : 5, result.Resources.Count);
                Assert.Equal(name == "tail" ? 0 : 2, result.CompletedWeaponTails.Count);
                if (name == "tail")
                {
                    Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 352 or 283 or 1271);
                    Assert.NotNull(result.Failure.ReloadContext);
                }
                else
                {
                    Assert.Null(result.Failure.ReloadContext);
                    Assert.Equal(result.Plan.RootPlan.Roots.Count - (name == "count-negative" ? 2 : 0),
                        result.Reads.Count);
                    if (name == "bandwidth-negative")
                        Assert.Equal(new[] { "cpu", "powergrid", "calibration", "droneBay", "launcherHardpoints",
                            "turretHardpoints" }, result.Resources.Select(r => r.Id));
                }
            }
        }
        return run;
    }

    internal static void Control(FileFixture files)
    {
        using var json = JsonDocument.Parse(File.ReadAllBytes(files.QueriesPath));
        Assert.Equal(new[] { "queries" }, json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(new[] { "--manifest", "--data-root", "--binding", "--request", "--queries" },
            files.Arguments.Where((_, i) => i % 2 == 1));
    }
}
