using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using Xunit;
using static NEngine.Integration.Tests.Dogma.Segmented.SegmentedChecks;

namespace NEngine.Integration.Tests.Dogma.Segmented;

public sealed class SegmentedPrefixTests
{
    [Theory]
    [InlineData("empty")] [InlineData("success")] [InlineData("cycle")]
    [InlineData("depth")] [InlineData("invalid")] [InlineData("structure")]
    [InlineData("fault")] [InlineData("prefix-cycle")] [InlineData("prefix-invalid")]
    public void Empty_qualification_preserves_original_prefix_branches(string scenario)
    {
        var f = Chain();
        f.Attribute(130, null);
        f.Attribute(131, 1);
        f.Modifier("loop", 131, 131, 2);
        if (scenario == "structure") f.Modifier("bad", 999, 1, 2);
        AttributeKey[] roots = scenario switch
        {
            "empty" => [], "cycle" => [Key(131)], "depth" => [Key(129)],
            "invalid" => [Key(999)], "fault" => [Key(130)],
            "prefix-cycle" => [Key(1), Key(131)], "prefix-invalid" => [Key(1), Key(999)],
            _ => [Key(1), Key(129)],
        };
        var old = DogmaProgramCompiler.CompilePrefix(f.Input(), roots);
        var actual = DogmaProgramCompiler.CompileSegmentedPrefix(f.Input(), [], roots);
        Assert.Empty(actual.QualificationRootSlots);
        Assert.Equal(old.Error, actual.Error);
        Assert.Equal(old.Location, actual.Location);
        Assert.Equal(old.StoppedRootIndex, actual.StoppedRootIndex);
        Assert.Equal(old.StoppedRootIndex < 0 ? GraphRootSegment.None : GraphRootSegment.User,
            actual.StoppedSegment);
        if (old.Value is null) Assert.Null(actual.Value);
        else
        {
            Assert.NotNull(actual.Value);
            Assert.Equal(old.Value.RootCount, actual.Value.RootCount);
            var a = old.Value.CreateState(); var b = actual.Value.CreateState();
            using var oldBytes = new StateWriter(); using var newBytes = new StateWriter();
            a.WriteState(oldBytes); b.WriteState(newBytes);
            Assert.Equal(oldBytes.Finish(), newBytes.Finish());
            Assert.Equal(AttributeEvaluationReplay.ReplayInitialEvaluation(old.Value.Program).Events,
                AttributeEvaluationReplay.ReplayInitialEvaluation(actual.Value.Program).Events);
            Assert.Equal(old.Value.Program.SlotCount, actual.Value.Program.SlotCount);
            for (var i = 0; i < old.Value.RootCount; i++)
                Assert.Equal(old.Value.RootSlot(i), actual.Value.RootSlot(i));
            for (var i = 0; i < old.Value.Program.SlotCount; i++)
            {
                Assert.Equal(old.Value.Key(i), actual.Value.Key(i));
                Assert.Equal(a.FaultOf(i), b.FaultOf(i));
            }
            Check(f, actual);
        }
    }

    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Deep_chain_cold_and_leaf_warm_caches_are_independent(bool qualificationWarm, bool userWarm)
    {
        var f = Chain();
        AttributeKey[] q = qualificationWarm ? [Key(1), Key(129)] : [Key(129), Key(1)];
        AttributeKey[] u = userWarm ? [Key(1), Key(129)] : [Key(129), Key(1)];
        var actual = DogmaProgramCompiler.CompileSegmentedPrefix(f.Input(), q, u);
        Assert.Equal(qualificationWarm && userWarm ? GraphError.None : GraphError.UnsupportedQueryDepth,
            actual.Error);
        Assert.Equal(!qualificationWarm ? GraphRootSegment.Qualification
            : !userWarm ? GraphRootSegment.User : GraphRootSegment.None, actual.StoppedSegment);
        Assert.Equal(qualificationWarm && userWarm ? -1 : 0, actual.StoppedRootIndex);
        Assert.Equal(qualificationWarm ? 2 : 0, actual.QualificationRootSlots.Count);
        Assert.Equal(qualificationWarm && userWarm ? 2 : 0, actual.Value!.RootCount);
        if (qualificationWarm && !userWarm) Assert.True(actual.Value.TrySlot(Key(129), out _));
        Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(
            () => new DogmaEvaluator(f.Oracle).Evaluate("ship", 129)).Code);
        var warmed = new DogmaEvaluator(f.Oracle);
        warmed.Evaluate("ship", 1);
        var single = DogmaProgramCompiler.CompilePrefix(f.Input(), [Key(1), Key(129)]).Value!;
        Bits(warmed.Evaluate("ship", 129).Value, single.CreateState().Get(single.RootSlot(1)));
        Check(f, actual);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Failure_rolls_back_only_its_segment_and_retains_other_segments_dependencies(bool inQualification)
    {
        var f = new GraphFixture();
        for (var i = 1; i <= 5; i++) f.Attribute(i, i);
        f.Modifier("a", 1, 3, 2);
        f.Modifier("b", 2, 3, 2);
        f.Modifier("c", 4, 3, 2);
        f.Modifier("loop", 4, 4, 2);
        AttributeKey[] q = inQualification ? [Key(5), Key(3)] : [Key(1), Key(5)];
        AttributeKey[] u = inQualification ? [Key(999)] : [Key(5), Key(3), Key(2)];
        var result = DogmaProgramCompiler.CompileSegmentedPrefix(f.Input(), q, u);
        Assert.Equal(GraphError.UnsupportedCycle, result.Error);
        Assert.Equal(inQualification ? GraphRootSegment.Qualification : GraphRootSegment.User,
            result.StoppedSegment);
        Assert.Equal(1, result.StoppedRootIndex);
        Assert.Equal(inQualification ? 1 : 2, result.QualificationRootSlots.Count);
        Assert.Equal(inQualification ? 0 : 1, result.Value!.RootCount);
        Assert.Equal(!inQualification, result.Value.TrySlot(Key(1), out _));
        Assert.True(result.Value.TrySlot(Key(5), out _));
        for (var i = 2; i <= 4; i++) Assert.False(result.Value.TrySlot(Key(i), out _));
        Check(f, result);
    }
}
