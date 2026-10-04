using NEngine.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.Dogma.GraphFixture;
using static NEngine.Integration.Tests.Dogma.Segmented.SegmentedChecks;

namespace NEngine.Integration.Tests.Dogma.Segmented;

public sealed class SegmentedFaultTests
{
    [Theory]
    [InlineData("qualification")] [InlineData("both")]
    [InlineData("qualification-unsupported")] [InlineData("user-unsupported")]
    [InlineData("user-fault-unsupported")]
    public void Numerical_faults_remain_visible_separately_from_compile_stop(string scenario)
    {
        var f = new GraphFixture();
        f.Attribute(1, null); f.Attribute(2, 2); f.Attribute(3, 3); f.Attribute(4, 4);
        f.Modifier("loop", 4, 4, 2);
        f.Modifier("zero", 2, 3, 2, Binary("divide", Constant(1), Constant(0)));
        AttributeKey[] q = scenario switch
        {
            "qualification-unsupported" => [Key(1), Key(4)],
            "user-fault-unsupported" => [Key(2)],
            _ => [Key(1)],
        };
        AttributeKey[] u = scenario switch
        {
            "both" => [Key(2), Key(3)],
            "user-unsupported" => [Key(2), Key(4)],
            "user-fault-unsupported" => [Key(2), Key(3), Key(4)],
            _ => [Key(2)],
        };
        var result = DogmaProgramCompiler.CompileSegmentedPrefix(f.Input(), q, u);
        var unsupported = scenario.Contains("unsupported", StringComparison.Ordinal);
        Assert.Equal(unsupported ? GraphError.UnsupportedCycle : GraphError.None, result.Error);
        Assert.Equal(scenario == "qualification-unsupported" ? GraphRootSegment.Qualification
            : unsupported ? GraphRootSegment.User : GraphRootSegment.None, result.StoppedSegment);
        Assert.Equal(unsupported ? scenario == "user-fault-unsupported" ? 2 : 1 : -1, result.StoppedRootIndex);
        var compiled = result.Value!;
        var state = compiled.CreateState();
        Assert.Equal(scenario == "user-fault-unsupported" ? AttributeFault.None : AttributeFault.DefaultMissing,
            state.FaultOf(Assert.Single(result.QualificationRootSlots)));
        Assert.Equal(scenario is "both" or "user-fault-unsupported" ? 1 : -1, compiled.FirstFaultedRoot(state));
        Assert.Equal(scenario == "qualification-unsupported" ? 0
            : scenario is "both" or "user-fault-unsupported" ? 2 : 1, compiled.RootCount);
        if (compiled.RootCount > 0) Assert.Equal(Key(2), compiled.RootKey(0));
        Check(f, result);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Invalid_root_returns_no_program_and_original_segment_index(bool qualification, bool prior)
    {
        var f = Chain();
        AttributeKey[] invalid = prior ? [Key(1), Key(999)] : [Key(999)];
        var result = DogmaProgramCompiler.CompileSegmentedPrefix(f.Input(),
            qualification ? invalid : [Key(1)], qualification ? [Key(2)] : invalid);
        Assert.Null(result.Value);
        Assert.Empty(result.QualificationRootSlots);
        Assert.Equal(GraphError.RootReference, result.Error);
        Assert.Equal(Key(999).ToString(), result.Location);
        Assert.Equal(prior ? 1 : 0, result.StoppedRootIndex);
        Assert.Equal(qualification ? GraphRootSegment.Qualification : GraphRootSegment.User, result.StoppedSegment);
    }

    [Fact]
    public void Structure_error_precedes_either_segment()
    {
        var f = Chain();
        f.Modifier("bad", 999, 1, 2);
        var result = DogmaProgramCompiler.CompileSegmentedPrefix(f.Input(), [Key(999)], [Key(999)]);
        Assert.Null(result.Value);
        Assert.Empty(result.QualificationRootSlots);
        Assert.Equal(GraphError.ModifierReference, result.Error);
        Assert.Equal(GraphRootSegment.None, result.StoppedSegment);
        Assert.Equal(-1, result.StoppedRootIndex);
        Assert.Equal("bad", result.Location);
    }
}
