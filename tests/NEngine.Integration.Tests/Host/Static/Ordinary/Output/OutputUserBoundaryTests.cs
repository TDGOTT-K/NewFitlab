using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

public sealed class OutputUserBoundaryTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Qualification_warm_leaf_does_not_forge_user_eligibility_or_unsupported_reads(bool userWarm)
    {
        var files = WeaponTailFixture.Files();
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        for (var i = 0; i < 128; i++)
        {
            var row = InstanceFixture.Attribute(990100 + i); row["defaultValue"] = 1;
            row["minAttributeID"] = i == 127 ? 1795 : 990101 + i; definitions.Add(row);
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray()); files.Seal();
        StaticAttributeQuery[] users = userWarm
            ? [new("bad", 49), new("module.z.gun.20", 1795), new("module.z.gun.20", 990100, true)]
            : [new("bad", 49), new("module.z.gun.20", 990100, true), new("module.z.gun.20", 1795)];
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request(1)), users);
        OutputModelAssertions.Check(run); var evaluation = run.Value.Evaluation!;
        Assert.True(run.Value.Qualification!.IsComplete);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.Equal(userWarm ? 2 : 0, evaluation.CompletedRootIndices.Count);
        Assert.Equal(userWarm ? -1 : 1, evaluation.UnsupportedQueryIndex);
        Assert.Equal(userWarm ? StaticQueryStatus.Success : StaticQueryStatus.NotEvaluated,
            evaluation.Results[2].Status);
        if (!userWarm)
        {
            Assert.Equal(StaticQueryStatus.UnsupportedQueryDepth, evaluation.Results[1].Status);
            Assert.Empty(run.Explanation.Explanation!.Reads);
            Assert.Contains(run.Explanation.Explanation.Slots, s => s.Key.Attribute == 1795);
            Assert.DoesNotContain(run.Explanation.Explanation.Slots, s => s.Key.Attribute == 990100);
        }
        else Assert.Equal(new[] { 1, 2 }, run.Explanation.Explanation!.Reads.Select(r => r.RequestIndex));
    }

    [Fact]
    public void Consumer_diagnostic_blocks_users_without_inventing_a_numeric_failure()
    {
        var files = WeaponTailFixture.Files();
        NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 10, 14, 1); files.Seal();
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request()),
            [new("missing", 49), new("ship", 999999), new("ship", 49), new("ship", 48)]);
        OutputModelAssertions.Check(run); var result = run.Value.Qualification!;
        Assert.True(result.IsComplete); Assert.False(result.PermitsUserReads); Assert.Null(result.Failure);
        Assert.Equal("SLOT_UNAVAILABLE", Assert.Single(result.Diagnostics).Code);
        var value = run.Value.Evaluation!;
        Assert.Equal(EveNativeQualificationStatus.BlockedByConsumer, value.Qualification!.Status);
        Assert.Equal(StaticQueryStatus.UnknownItem, value.Results[0].Status);
        Assert.Equal(StaticQueryStatus.UnknownAttribute, value.Results[1].Status);
        Assert.All(value.Results.Skip(2), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
        Assert.Empty(value.CompletedRootIndices); Assert.Empty(run.Explanation.Explanation!.Reads);
    }

    [Fact]
    public void User_fault_keeps_original_indices_sparse_prefix_and_unread_suffix()
    {
        var files = WeaponTailFixture.Files(); OutputNumericTests.AddUserEffect(files, 1, 0, operation: 5);
        files.Seal(); var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(WeaponTailFixture.Request(1)),
            [new("bad", 49), new("ship", 48), new("ship", 990030), new("ship", 49)]);
        OutputModelAssertions.Check(run); var evaluation = run.Value.Evaluation!;
        Assert.Equal(2, evaluation.FirstFaultIndex); Assert.Equal(new[] { 1 }, evaluation.CompletedRootIndices);
        Assert.Equal(StaticQueryStatus.NotEvaluated, evaluation.Results[3].Status);
        Assert.Equal(new[] { 1, 2 }, run.Explanation.Explanation!.Reads.Select(r => r.RequestIndex));
        Assert.Equal(new[] { 0, 1 }, run.Explanation.Explanation.Reads.Select(r => r.RootOrdinal));
        Assert.Null(evaluation.Results[2].Value); Assert.Null(evaluation.Results[2].ValueBits);
    }
}
