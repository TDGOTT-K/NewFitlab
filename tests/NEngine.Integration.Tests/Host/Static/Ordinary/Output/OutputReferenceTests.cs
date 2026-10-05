using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

public sealed class OutputReferenceTests
{
    [Fact]
    public void Complete_approved_history_and_original_consumers_remain_executable()
    {
        // All fields, original bytes, Data/Plan, complete Sources, Store and historical PE/PDB identity.
        new MixedTailReferenceTests().AllSixPublicResultsAndSourcesMatchCompleteApprovedHistory();
    }

    [Theory]
    [InlineData("gun-missile")] [InlineData("missile-gun")]
    [InlineData("first-flight-later-final")] [InlineData("first-reload-later-final")]
    [InlineData("final56-skip-raw1")] [InlineData("final56-select-raw2")]
    public void All_six_real_scope4_outputs_preserve_full_models_and_frozen_common_semantics(string id)
    {
        var c = MixedTailCases.All.Single(x => x.Id == id);
        var files = MixedTailCases.Files(c, []); var input = MixedTailCases.Input(c);
        var directory = Path.Combine(MixedTailBundle.DirectoryPath, "observations/cases", id);
        Assert.Equal(input, File.ReadAllBytes(Path.Combine(directory, "input.json")));
        Assert.Equal(files.ManifestBytes, File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        foreach (var (path, bytes) in files.Content)
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(directory, "files", path)));
        using var fixture = new WeaponFixture(files, input);
        var run = OutputPipeline.Run(fixture.Data, input);
        OutputModelAssertions.Check(run);
        var expected = MixedTailBundle.Read("observations/cases/" + id + "/observed.json");
        foreach (var (qualification, graph, replay) in new[]
        {
            (run.Value.Qualification!, run.Value.GraphAdmission!.Query!, (EveNativeQueryExplanation?)null),
            (run.Explanation.Qualification!, run.Explanation.GraphAdmission!.Query!, run.Explanation.Explanation),
        })
        {
            WeaponTailAssertions.Outcome(expected, qualification);
            WeaponTailAssertions.Layout(qualification.Plan); WeaponTailAssertions.Actual(qualification);
            FinalWeaponAssertions.Sources(qualification, graph, expected["Analysis"], replay);
            Assert.Equal(5, qualification.Resources.Count);
            Assert.Same(qualification.Plan.InstancePlan, qualification.Plan.WeaponPlan!.ChargeValidation.Plan);
            if (id == "final56-skip-raw1")
            {
                var first = qualification.CompletedWeaponTails[0];
                Assert.Equal(1, first.Pair.Module.Attributes[56].Value);
                Assert.Equal(0.9, Assert.Single(first.Reads).Value);
                Assert.Null(first.Reload); Assert.Equal("ONE_CHARGE_PER_ACTIVATION_REQUIRED", first.Reason);
                Assert.Equal(qualification.Plan.RootPlan.Roots.Count - 3, qualification.Reads.Count);
                Assert.DoesNotContain(qualification.Reads, r => r.Key.Item == first.Pair.Module.Id
                    && r.Key.Attribute is 38 or 1795);
                Assert.Contains(qualification.Reads, r => r.PlanOrdinal != r.ReadIndex);
                if (replay is not null) Assert.DoesNotContain(replay.Slots, s => s.Key.Item == first.Pair.Module.Id
                    && s.Key.Attribute is 38 or 1795);
            }
            if (id == "final56-select-raw2")
            {
                var first = qualification.CompletedWeaponTails[0];
                Assert.Equal(2, first.Pair.Module.Attributes[56].Value);
                Assert.Equal(1, first.Reads[0].Value); Assert.Equal(200, first.Reload!.Projection!.MagazineCharges);
            }
            if (id.StartsWith("first-", StringComparison.Ordinal))
            {
                Assert.Empty(qualification.CompletedWeaponTails); Assert.Single(qualification.CompletedWeaponChecks);
                Assert.Null(qualification.Failure!.Attempt); Assert.Null(qualification.Failure.ReadIndex);
                Assert.Equal(id == "first-reload-later-final", qualification.Failure.ReloadContext is not null);
                // All-module group checks are an earlier real prefix, not a second weapon-final attempt.
                Assert.Contains(qualification.Reads, r => r.Key.Item == "module.z.gun.20" && r.Key.Attribute == 1544);
                Assert.DoesNotContain(qualification.Reads, r => r.Key.Item is "module.z.gun.20" or "charge.z.gun.20"
                    && r.Key.Attribute is 114 or 116 or 117 or 118 or 51);
                if (replay is not null) Assert.Empty(replay.Reads);
            }
        }
    }
}
