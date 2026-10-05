using System.Text.Json.Nodes;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary;

[Collection("T119Files")]
public sealed class OrdinaryFilesTests
{
    [Fact]
    public void Complete_approved_reference_is_verified_without_recapture()
    {
        var path = Path.Combine(MixedTailBundle.DirectoryPath, "manifest.json");
        Assert.Equal("f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786",
            StaticDataFixture.Hash(File.ReadAllBytes(path)));
        MixedTailBundle.Verify();
    }

    [Theory]
    [InlineData("instance", EveNativeStaticState.InstanceRejected)]
    [InlineData("charge", EveNativeStaticState.ChargeRejected)]
    [InlineData("application", EveNativeStaticState.ApplicationRejected)]
    [InlineData("planning", EveNativeStaticState.QualificationRejected)]
    [InlineData("consumer", EveNativeStaticState.QualificationRejected)]
    [InlineData("graph", EveNativeStaticState.GraphRejected)]
    [InlineData("success", EveNativeStaticState.Evaluated)]
    public void All_host_states_and_both_qualification_boundaries_keep_complete_stage_bytes(
        string stage, EveNativeStaticState expected)
    {
        var data = WeaponTailFixture.Files(capacity: stage == "consumer" ? 0 : 1, volume: 1);
        var request = WeaponTailFixture.Request(1);
        if (stage == "charge") WeaponSourceFixture.Value(data, 20, 51, 0);
        if (stage == "application") request["items"]![0]!["overheated"] = true;
        if (stage == "planning")
        {
            var definitions = ApplicationFixture.Rows(data, "dogmaAttributes");
            definitions.Remove(definitions.Single(a => a["_key"]!.GetValue<int>() == 102));
            InstanceFixture.Rows(data, "dogmaAttributes", definitions.ToArray());
        }
        data.Seal();
        var input = stage == "instance" ? System.Text.Encoding.UTF8.GetBytes("{}") : InstanceFixture.Bytes(request);
        StaticAttributeQuery[] queries = stage == "graph" ? [] : [new("ship", 49), new("ship", 48)];
        using var files = OrdinaryFileChecks.Create(data, input, queries);
        var run = OrdinaryFileChecks.Check(data, input, queries, files);
        Assert.Equal(expected, run.Value.State); Assert.Equal(expected, run.Explanation.State);
        Assert.Equal(stage == "success" ? 0 : 1, OrdinaryFileChecks.Run(files, false).ExitCode);
        if (stage == "planning") { Assert.Null(run.Value.GraphAdmission); Assert.Null(run.Value.Evaluation); }
        if (stage == "consumer")
        {
            Assert.NotNull(run.Value.GraphAdmission); Assert.NotNull(run.Value.Evaluation);
            Assert.Empty(run.Value.Evaluation.CompletedRootIndices);
            Assert.Empty(run.Explanation.Explanation!.Reads);
        }
    }

    [Theory]
    [InlineData("empty")] [InlineData("duplicate")] [InlineData("budget")]
    [InlineData("zero")] [InlineData("negative")] [InlineData("empty-item")]
    [InlineData("unknown")] [InlineData("default")]
    public void Query_semantics_belong_to_original_host_without_normalization(string kind)
    {
        var data = WeaponTailFixture.Files();
        var definitions = ApplicationFixture.Rows(data, "dogmaAttributes");
        var row = InstanceFixture.Attribute(990030); row["defaultValue"] = -0.0; definitions.Add(row);
        InstanceFixture.Rows(data, "dogmaAttributes", definitions.ToArray()); data.Seal();
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request(1));
        StaticAttributeQuery[] queries = kind switch
        {
            "empty" => [], "duplicate" => [new("ship", 49), new("ship", 49)],
            "budget" => Enumerable.Range(0, 257).Select(i => new StaticAttributeQuery("ship", 49 + i)).ToArray(),
            "zero" => [new("ship", 0)], "negative" => [new("ship", -1)], "empty-item" => [new("", 49)],
            "default" => [new("ship", 990030)], _ => [new(" ship ", 49), new("ship", 999999), new("ship", 49)]
        };
        using var files = OrdinaryFileChecks.Create(data, input, queries);
        var run = OrdinaryFileChecks.Check(data, input, queries, files);
        Assert.Equal(1, OrdinaryFileChecks.Run(files, false).ExitCode);
        if (kind is "empty" or "duplicate" or "budget")
            Assert.Equal(EveNativeStaticState.GraphRejected, run.Value.State);
        if (kind == "unknown")
        {
            Assert.Equal(StaticQueryStatus.UnknownItem, run.Value.Evaluation!.Results[0].Status);
            Assert.Equal(StaticQueryStatus.UnknownAttribute, run.Value.Evaluation.Results[1].Status);
            Assert.Equal(StaticQueryStatus.Success, run.Value.Evaluation.Results[2].Status);
        }
        if (kind == "default")
        {
            Assert.Equal(StaticQueryStatus.DefaultNotAllowed, run.Value.Evaluation!.Results[0].Status);
            OrdinaryFileChecks.Control(files, [new("ship", 990030, true)]);
            var allowed = OrdinaryFileChecks.Check(data, input, [new("ship", 990030, true)], files);
            Assert.Equal(long.MinValue, allowed.Value.Evaluation!.Results[0].ValueBits);
            Assert.Equal(0, OrdinaryFileChecks.Run(files, false).ExitCode);
        }
    }
}
