using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph;

public sealed class EveNativeQueryTests
{
    [Fact]
    public void UnknownMissingAndAuthorizedDefaultsAreIndependentQueryStates()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, rows => rows.Single(d => d["_key"]!.GetValue<int>() == 547)
            ["defaultValue"] = -0.0);
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var query = NativeGraphFixture.Query(fixture, roots: [new("absent", 37), new("ship", 999999),
            new("ship", 547), new("module.gun2", 547, true), new("ship", 596), new("ship", 37)]);
        var result = query.Evaluate();
        Assert.Equal(new[] { StaticQueryStatus.UnknownItem, StaticQueryStatus.UnknownAttribute,
            StaticQueryStatus.DefaultNotAllowed, StaticQueryStatus.Success, StaticQueryStatus.MissingValue,
            StaticQueryStatus.Success }, result.Results.Select(r => r.Status));
        Assert.Equal(long.MinValue, result.Results[3].ValueBits);
        Assert.Equal("declared_dogma_default", result.Results[3].Origin);
        Assert.Equal(new[] { 3, 5 }, result.CompletedRootIndices); Assert.Equal(-1, result.FirstFaultIndex);
        Assert.All(result.Results.Where(r => r.Status != StaticQueryStatus.Success), r => Assert.Null(r.ValueBits));
        NativeGraphFixture.Compare(fixture, query);
    }

    [Theory]
    [InlineData(1, 0.0, true, true, AttributeFault.DivideByZero)]
    [InlineData(2, 2.0, false, true, AttributeFault.DefaultMissing)]
    [InlineData(2, 2.0, true, false, AttributeFault.DefaultMissing)]
    public void NumericFaultKeepsSuccessfulPrefixAndOriginalIndices(int operation, double source,
        bool hasSource, bool targetBase, AttributeFault fault)
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(operation, source, hasSource, targetBase),
            EffectFixture.Request());
        var query = NativeGraphFixture.Query(fixture, [new("module.gun2", 9000)],
            [new("absent", 37), new("pilot", 192), new("ship", 37), new("charge.gun2", 37),
                new("ship", 99999), new("module.gun2", 114, true)]);
        NativeGraphFixture.Compare(fixture, query);
        var result = query.Evaluate();
        Assert.Equal(2, result.FirstFaultIndex); Assert.Equal(new[] { 1 }, result.CompletedRootIndices);
        Assert.Equal(fault, result.Results[2].Fault); Assert.Equal("queries[2]", result.Results[2].Location);
        Assert.Equal(fault == AttributeFault.DefaultMissing ? StaticQueryStatus.MissingValue
            : StaticQueryStatus.ArithmeticFault, result.Results[2].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Results[3].Status);
        Assert.Equal(StaticQueryStatus.UnknownAttribute, result.Results[4].Status);
        Assert.All(result.Results.Skip(2), r => Assert.Null(r.ValueBits));
        var reordered = NativeGraphFixture.Query(fixture, query.Selections.ToArray(),
            [new("charge.gun2", 37), new("ship", 37), new("pilot", 192)]);
        NativeGraphFixture.Compare(fixture, reordered);
        Assert.Equal(1, reordered.Evaluate().FirstFaultIndex);
        Assert.Equal(query.GraphSha256, reordered.GraphSha256);
    }

    [Fact]
    public void AssignmentConflictComparesTheZeroSignBit()
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(7, 0.0), EffectFixture.Request());
        var query = NativeGraphFixture.Query(fixture, [new("ship", 9000), new("module.gun2", 9000)],
            [new("pilot", 192), new("ship", 37), new("charge.gun2", 37)]);
        NativeGraphFixture.Compare(fixture, query);
        Assert.Equal(AttributeFault.AssignmentConflict, query.Evaluate().Results[1].Fault);
        var reordered = NativeGraphFixture.Query(fixture, query.Selections.Reverse().ToArray(),
            query.Queries.ToArray());
        NativeGraphFixture.Compare(fixture, reordered);
        Assert.Equal(query.Evaluate().Results.Select(r => (r.Status, r.ValueBits, r.Fault)),
            reordered.Evaluate().Results.Select(r => (r.Status, r.ValueBits, r.Fault)));
    }

    [Fact]
    public void ModifiedDefaultDoesNotRequireExplicitDefaultAuthorization()
    {
        var files = NativeGraphFixture.Files(targetBase: false);
        NativeGraphFixture.Definitions(files, rows => rows.Single(d => d["_key"]!.GetValue<int>() == 37)
            ["defaultValue"] = 3.0);
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var query = NativeGraphFixture.Query(fixture, [new("module.gun2", 9000)]);
        NativeGraphFixture.Compare(fixture, query);
        Assert.Equal(5.0, query.Evaluate().Results[0].Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnqueriedCycleIsLegalAndEarlierNumericFaultMasksUnsupportedSuffix(bool firstFault)
    {
        var modifiers = new[] { EffectFixture.Modifier(function: "ItemModifier", from: 114, target: 114) };
        var files = NativeGraphFixture.Files(hasSource: false, modifiers: modifiers);
        if (firstFault)
        {
            NativeGraphFixture.Definitions(files, rows => rows.Single(d => d["_key"]!.GetValue<int>() == 37)
                ["minAttributeID"] = 596);
        }
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var query = NativeGraphFixture.Query(fixture, [new("ship", 9000)],
            [new("pilot", 192), new("ship", 37), new("ship", 114), new("charge.gun2", 37), new("bad", 37)]);
        var result = query.Evaluate();
        Assert.Equal(2, result.UnsupportedQueryIndex);
        Assert.Equal(firstFault ? StaticQueryStatus.NotEvaluated : StaticQueryStatus.UnsupportedCycle,
            result.Results[2].Status);
        Assert.Equal(firstFault ? 1 : -1, result.FirstFaultIndex);
        Assert.Equal(StaticQueryStatus.Success, result.Results[0].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Results[3].Status);
        Assert.Equal(StaticQueryStatus.UnknownItem, result.Results[4].Status);
        Assert.Equal(AttributeFault.None, result.Results[2].Fault);
        NativeGraphFixture.Compare(fixture, query);
        if (!firstFault)
        {
            var expected = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, query.Selections);
            var oracle = new NEngine.Core.Dogma.DogmaEvaluator(expected.Graph);
            Assert.Equal("DOGMA_CYCLE", Assert.Throws<NEngine.Core.EngineException>(
                () => oracle.Evaluate("ship", 114)).Code);
        }
        var unqueried = NativeGraphFixture.Query(fixture, query.Selections.ToArray(), [new("pilot", 192)]);
        NativeGraphFixture.Compare(fixture, unqueried);
    }

    [Fact]
    public void DepthLimitUsesOrderedDependencyCacheRatherThanGlobalMaximum()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, rows =>
        {
            for (var i = 0; i < 129; i++)
            {
                var row = InstanceFixture.Attribute(9000 + i); row["defaultValue"] = 1.0;
                if (i < 128) row["minAttributeID"] = 9001 + i;
                rows.Add(row);
            }
        });
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var shallowFirst = NativeGraphFixture.Query(fixture, roots: [new("ship", 9001, true), new("ship", 9000, true)]);
        NativeGraphFixture.Compare(fixture, shallowFirst);
        Assert.All(shallowFirst.Evaluate().Results, r => Assert.Equal(StaticQueryStatus.Success, r.Status));
        var deepFirst = NativeGraphFixture.Query(fixture, roots: [new("ship", 9000, true), new("ship", 9001, true)]);
        var result = deepFirst.Evaluate();
        Assert.Equal(0, result.UnsupportedQueryIndex); Assert.Equal(-1, result.FirstFaultIndex);
        Assert.Equal(StaticQueryStatus.UnsupportedQueryDepth, result.Results[0].Status);
        Assert.Equal(AttributeFault.None, result.Results[0].Fault);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Results[1].Status);
        Assert.Equal(shallowFirst.GraphSha256, deepFirst.GraphSha256);
        var oracle = new NEngine.Core.Dogma.DogmaEvaluator(NativeGraphOracle.Project(fixture.Plan));
        Assert.Equal("DOGMA_CYCLE", Assert.Throws<NEngine.Core.EngineException>(
            () => oracle.Evaluate("ship", 9000)).Code);
    }
}
