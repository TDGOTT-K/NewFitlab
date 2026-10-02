using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.Dogma.GraphFixture;

namespace NEngine.Integration.Tests.Dogma;

public sealed class CompilerTests
{
    [Theory]
    [InlineData("default")] [InlineData("item")] [InlineData("unused-missing")]
    [InlineData("unused-cycle")] [InlineData("formula")]
    [InlineData("lower")] [InlineData("upper")] [InlineData("bounds-fault")]
    [InlineData("divide-fault")] [InlineData("domain-fault")]
    [InlineData("assignment-fault")] [InlineData("source-precedence")]
    public void TwelveStaticGraphsMatchOracleRootBitsOrFault(string scenario)
    {
        var fixture = Case(scenario);
        var result = DogmaProgramCompiler.Compile(fixture.Input(), [fixture.Root]);
        Assert.True(result.Compiled, result.ToString());
        var compiled = result.Value!;
        var actual = compiled.CreateState();
        var oracle = new DogmaEvaluator(fixture.Oracle);
        double expected = 0;
        var exception = Record.Exception(() => expected = oracle.Evaluate("ship", 1).Value);
        if (exception is EngineException failure)
        {
            Assert.Equal(failure.Code, Code(actual.FaultOf(compiled.RootSlot(0))));
            Assert.Equal(0, compiled.FirstFaultedRoot(actual));
        }
        else
        {
            Assert.Null(exception);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected),
                BitConverter.DoubleToInt64Bits(actual.Get(compiled.RootSlot(0))));
            Assert.Equal(-1, compiled.FirstFaultedRoot(actual));
        }
    }

    [Fact]
    public void FormulaUsesOnlyActualReferencesRatherThanNominalSource()
    {
        var fixture = new GraphFixture();
        fixture.Attribute(1, 1);
        fixture.Attribute(2, null);
        fixture.Attribute(3, 4);
        fixture.Modifier("formula", 2, 1, 2, Binary("add", Reference(3), Constant(2)));
        var result = DogmaProgramCompiler.Compile(fixture.Input(), [fixture.Root]).Value!;
        Assert.Equal(2, result.Program.SlotCount);
        Assert.False(result.TrySlot(new("ship", 2), out _));
        Assert.Equal(7, result.CreateState().Get(result.RootSlot(0)));
    }

    [Fact]
    public void UnusedMalformedModifierStillFailsStructuralValidation()
    {
        var fixture = Case("default");
        fixture.Modifier("invalid", 999, 1, 2);
        Assert.Equal("DOGMA_MODIFIER", Assert.Throws<EngineException>(() => new DogmaEvaluator(fixture.Oracle)).Code);
        Assert.Equal(GraphError.ModifierReference, DogmaProgramCompiler.Compile(fixture.Input(), [fixture.Root]).Error);
    }

    [Fact]
    public void QueryOrderCacheAllowsDeepGraphWhenDependenciesAreQueriedFirst()
    {
        var fixture = new GraphFixture();
        for (var i = 1; i <= 129; i++)
        {
            fixture.Attribute(i, 1);
            if (i > 1) fixture.Modifier("m" + i, i - 1, i, 2);
        }
        var deep = new AttributeKey("ship", 129);
        Assert.Equal(GraphError.UnsupportedQueryDepth, DogmaProgramCompiler.Compile(fixture.Input(), [deep]).Error);
        Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(
            () => new DogmaEvaluator(fixture.Oracle).Evaluate("ship", 129)).Code);
        var roots = Enumerable.Range(1, 129).Select(i => new AttributeKey("ship", i)).ToArray();
        var compiled = DogmaProgramCompiler.Compile(fixture.Input(), roots).Value!;
        var state = compiled.CreateState();
        var evaluator = new DogmaEvaluator(fixture.Oracle);
        for (var i = 0; i < roots.Length; i++)
            Assert.Equal(BitConverter.DoubleToInt64Bits(evaluator.Evaluate("ship", i + 1).Value),
                BitConverter.DoubleToInt64Bits(state.Get(compiled.RootSlot(i))));
        Assert.Equal(129, compiled.Program.MaxDepth);
    }

    [Fact]
    public void CompilationOwnsValuesAndCanonicalSlotMapping()
    {
        var fixture = Case("formula");
        var graph = fixture.Input();
        var first = DogmaProgramCompiler.Compile(graph, [fixture.Root]).Value!;
        var second = DogmaProgramCompiler.Compile(graph with
        {
            Definitions = graph.Definitions.Reverse().ToArray(), Modifiers = graph.Modifiers.Reverse().ToArray()
        }, [fixture.Root]).Value!;
        ((NEngine.Dogma.AttributeDefinition[])graph.Definitions)[0] = new(1, 999, true);
        for (var i = 0; i < first.Program.SlotCount; i++) Assert.Equal(first.Key(i), second.Key(i));
        Assert.Equal(13, first.CreateState().Get(first.RootSlot(0)));
        Assert.Equal(13, second.CreateState().Get(second.RootSlot(0)));
    }

    [Fact]
    public void RootFaultOrderIsCallerOrder()
    {
        var fixture = new GraphFixture();
        fixture.Attribute(1, null);
        fixture.Attribute(2, 1);
        var result = DogmaProgramCompiler.Compile(fixture.Input(), [new("ship", 2), new("ship", 1)]).Value!;
        Assert.Equal(1, result.FirstFaultedRoot(result.CreateState()));
        Assert.Equal(new AttributeKey("ship", 1), result.RootKey(1));
    }

    [Fact]
    public void CrossItemIdentityAndPenaltyGroupsAreNotCollapsed()
    {
        var f = new GraphFixture();
        f.Attribute(1, 100, false);
        f.Attribute(2, 1);
        f.Oracle.Items.Add(new DogmaItem
        {
            Id = "other", OwnerId = "owner", ShipId = "ship",
            Attributes = new() { [1] = new(200, "fixture"), [2] = new(1.3, "fixture") }
        });
        f.Oracle.Items[0].Attributes[2] = new(0.7, "fixture");
        f.Oracle.Modifiers.Add(new("z", "other", 2, "ship", 1, 4, true, 0, "g1"));
        f.Oracle.Modifiers.Add(new("a", "other", 2, "ship", 1, 4, true, 0, "g1"));
        f.Oracle.Modifiers.Add(new("m", "other", 2, "ship", 1, 4, true, 0, "g2"));
        f.Oracle.Modifiers.Add(new("n", "ship", 2, "ship", 1, 4, true, 0, "g1"));
        var roots = new[] { new AttributeKey("ship", 1), new AttributeKey("other", 1) };
        var compiled = DogmaProgramCompiler.Compile(f.Input(), roots).Value!;
        var state = compiled.CreateState();
        var oracle = new DogmaEvaluator(f.Oracle);
        for (var i = 0; i < roots.Length; i++)
            Assert.Equal(BitConverter.DoubleToInt64Bits(oracle.Evaluate(roots[i].Item, roots[i].Attribute).Value),
                BitConverter.DoubleToInt64Bits(state.Get(compiled.RootSlot(i))));
        Assert.NotEqual(compiled.RootSlot(0), compiled.RootSlot(1));
    }

    [Fact]
    public void FormulaDepthLimitIsAdmissionFailureNotRuntimeStackOverflow()
    {
        var fixture = Case("default");
        var formula = Constant(1);
        for (var i = 0; i < 25; i++) formula = Binary("add", formula, Constant(1));
        fixture.Modifier("too-deep", 1, 1, 2, formula);
        Assert.Equal(GraphError.Formula, DogmaProgramCompiler.Compile(fixture.Input(), [fixture.Root]).Error);
        Assert.Throws<EngineException>(() => new DogmaEvaluator(fixture.Oracle));
    }

    [Fact]
    public void RequestedCycleIsExplicitlyUnsupportedRatherThanSilentlyIgnored()
    {
        var fixture = Case("unused-cycle");
        Assert.Equal(GraphError.UnsupportedCycle,
            DogmaProgramCompiler.Compile(fixture.Input(), [new("ship", 2)]).Error);
    }

    private static GraphFixture Case(string scenario)
    {
        var f = new GraphFixture();
        f.Attribute(1, 10, false, scenario is "lower" or "bounds-fault" ? 2 : null,
            scenario is "upper" or "bounds-fault" ? 3 : null);
        f.Attribute(2, scenario is "unused-missing" or "source-precedence" ? null : 12);
        f.Attribute(3, 4);
        switch (scenario)
        {
            case "item": f.Oracle.Items[0].Attributes.Add(1, new(18, "fixture")); break;
            case "unused-cycle": f.Modifier("loop", 2, 2, 2); break;
            case "formula": f.Modifier("formula", 2, 1, 2, Binary("divide", Reference(2), Reference(3))); break;
            case "divide-fault": f.Modifier("zero", 2, 1, 2, Binary("divide", Constant(1), Constant(0))); break;
            case "domain-fault": f.Modifier("domain", 2, 1, 2, Constant(0) with { RequirePositive = true }); break;
            case "assignment-fault": f.Modifier("a", 2, 1, 7); f.Modifier("b", 3, 1, 7); break;
            case "source-precedence":
                f.Oracle.Definitions[3] = f.Oracle.Definitions[3] with { DefaultValue = 0 };
                f.Modifier("zero", 3, 1, 1); f.Modifier("missing", 2, 1, 7); break;
        }
        return f;
    }

    private static string Code(AttributeFault fault) => fault switch
    {
        AttributeFault.DefaultMissing => "DOGMA_DEFAULT_MISSING",
        AttributeFault.DivideByZero => "DOGMA_DIVIDE_BY_ZERO",
        AttributeFault.AssignmentConflict => "DOGMA_ASSIGNMENT_CONFLICT",
        AttributeFault.BoundRange => "DOGMA_BOUND_RANGE", AttributeFault.FormulaDomain => "DOGMA_FORMULA_DOMAIN",
        _ => throw new InvalidOperationException("unexpected fault: " + fault)
    };
}
