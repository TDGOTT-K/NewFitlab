using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary;

[Collection("T119Files")]
public sealed class OrdinaryUserTests
{
    [Fact]
    public void User_fault_keeps_successful_prefix_fault_index_and_unread_suffix_in_both_modes()
    {
        var data = WeaponTailFixture.Files(); OutputNumericTests.AddUserEffect(data, 1, 0, operation: 5); data.Seal();
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request(1));
        StaticAttributeQuery[] queries = [new("bad", 49), new("ship", 48), new("ship", 990030), new("ship", 49)];
        using var files = OrdinaryFileChecks.Create(data, input, queries);
        var run = OrdinaryFileChecks.Check(data, input, queries, files); var e = run.Value.Evaluation!;
        Assert.Equal(EveNativeStaticState.Evaluated, run.Value.State); Assert.Equal(2, e.FirstFaultIndex);
        Assert.Equal(new[] { 1 }, e.CompletedRootIndices);
        Assert.Equal(StaticQueryStatus.ArithmeticFault, e.Results[2].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, e.Results[3].Status);
        Assert.Equal(new[] { 1, 2 }, run.Explanation.Explanation!.Reads.Select(r => r.RequestIndex));
        Assert.Equal(1, OrdinaryFileChecks.Run(files, false).ExitCode);
    }

    [Fact]
    public void Unsupported_user_depth_does_not_publish_or_forge_reads_after_warmed_qualification_leaf()
    {
        var data = WeaponTailFixture.Files(); var definitions = ApplicationFixture.Rows(data, "dogmaAttributes");
        for (var i = 0; i < 128; i++)
        {
            var row = InstanceFixture.Attribute(990100 + i); row["defaultValue"] = 1;
            row["minAttributeID"] = i == 127 ? 1795 : 990101 + i; definitions.Add(row);
        }
        InstanceFixture.Rows(data, "dogmaAttributes", definitions.ToArray()); data.Seal();
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request(1));
        StaticAttributeQuery[] queries = [new("bad", 49), new("module.z.gun.20", 990100, true),
            new("module.z.gun.20", 1795)];
        using var files = OrdinaryFileChecks.Create(data, input, queries);
        var run = OrdinaryFileChecks.Check(data, input, queries, files);
        Assert.Equal(1, run.Value.Evaluation!.UnsupportedQueryIndex);
        Assert.Equal(StaticQueryStatus.UnsupportedQueryDepth, run.Value.Evaluation.Results[1].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, run.Value.Evaluation.Results[2].Status);
        Assert.Empty(run.Explanation.Explanation!.Reads);
        Assert.DoesNotContain(run.Explanation.Explanation.Slots, s => s.Key.Attribute == 990100);
        Assert.Equal(1, OrdinaryFileChecks.Run(files, true).ExitCode);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Partial_tail_failure_keeps_prior_tail_warning_and_full_current_failure_context(bool missile)
    {
        var data = WeaponTailFixture.Files(missile: missile); var request = WeaponTailFixture.Request();
        WeaponTailFixture.SecondModule(data, request);
        Value(data, 21, 38, 0); Value(data, 10, 48, 0); Value(data, 10, 49, 2); Value(data, 10, 14, 1); data.Seal();
        var input = InstanceFixture.Bytes(request); StaticAttributeQuery[] queries = [new("ship", 49), new("ship", 48)];
        using var files = OrdinaryFileChecks.Create(data, input, queries);
        var run = OrdinaryFileChecks.Check(data, input, queries, files); var q = run.Value.Qualification!;
        Assert.Equal("EVE_RELOAD_VOLUME", q.Failure!.Code); Assert.Equal(2, q.CompletedWeaponChecks.Count);
        Assert.Single(q.CompletedWeaponTails); Assert.Equal(missile ? 2 : 0, q.CompletedMissileFlights.Count);
        Assert.Contains(q.Warnings, w => w.Code == "RESOURCE_EXCEEDED");
        Assert.Same(q.CompletedWeaponChecks[1], q.Failure.ReloadContext!.Final);
        Assert.Empty(run.Value.Evaluation!.CompletedRootIndices); Assert.Empty(run.Explanation.Explanation!.Reads);
    }

    [Fact]
    public void Actual_nonfinite_consumer_preserves_null_number_original_bits_and_class()
    {
        var data = WeaponTailFixture.Files(capacity: 1, volume: 1);
        WeaponSourceFixture.Value(data, 30, 116, 1e100); WeaponSourceFixture.Value(data, 20, 51, 1e-300); data.Seal();
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request());
        StaticAttributeQuery[] queries = [new("ship", 49)];
        using var files = OrdinaryFileChecks.Create(data, input, queries);
        var run = OrdinaryFileChecks.Check(data, input, queries, files);
        Assert.Equal("NON_FINITE", run.Value.Qualification!.Failure!.Code);
        Assert.True(double.IsPositiveInfinity(run.Value.Qualification.Failure.WeaponContext!.AttemptedValue!.Value));
        using var json = System.Text.Json.JsonDocument.Parse(OrdinaryFileChecks.Run(files, false).Output);
        var context = json.RootElement.GetProperty("qualification").GetProperty("failure").GetProperty("weaponContext");
        Assert.Equal(System.Text.Json.JsonValueKind.Null, context.GetProperty("attemptedValue").ValueKind);
        Assert.Equal("7ff0000000000000", context.GetProperty("attemptedValueBits").GetString());
        Assert.Equal("positiveInfinity", context.GetProperty("attemptedValueClass").GetString());
    }

    [Fact]
    public void Resource_warning_does_not_change_success_exit_or_alias_output_bytes()
    {
        var data = WeaponTailFixture.Files(); Value(data, 10, 48, 0); Value(data, 10, 49, 2); data.Seal();
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request(1));
        StaticAttributeQuery[] queries = [new("ship", 49)];
        using var files = OrdinaryFileChecks.Create(data, input, queries);
        var run = OrdinaryFileChecks.Check(data, input, queries, files);
        Assert.Contains(run.Value.Qualification!.Warnings, w => w.Code == "RESOURCE_EXCEEDED");
        Assert.Empty(run.Value.Qualification.Diagnostics);
        foreach (var explain in new[] { false, true })
        {
            var first = OrdinaryFileChecks.Run(files, explain); var second = OrdinaryFileChecks.Run(files, explain);
            Assert.Equal(0, first.ExitCode); Assert.Equal(first.Output, second.Output);
            Assert.NotSame(first.Output, second.Output); var original = second.Output[0]; first.Output[0] = 0;
            Assert.Equal(original, second.Output[0]);
        }
    }
}
