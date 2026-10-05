using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes.DeferredInitial;

public sealed class DeferredInitialFormulaBoundsTests
{
    [Theory]
    [InlineData(FormulaOp.Add, "add", 2.0, 3.0)]
    [InlineData(FormulaOp.Multiply, "multiply", 2.0, 3.0)]
    [InlineData(FormulaOp.Divide, "divide", 2.0, 3.0)]
    [InlineData(FormulaOp.Minimum, "minimum", -0.0, +0.0)]
    [InlineData(FormulaOp.Maximum, "maximum", -0.0, +0.0)]
    public void FormulaNodesOperandsAndApplicationMatchFrozen(FormulaOp operation, string oldOperation,
        double left, double right)
    {
        var fixture = Formula(operation, oldOperation, left, right, false);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 0);
        DeferredInitialAssertions.Oracle(fixture, trace, 0);
        var nodes = trace.Events.Where(e => e.Kind == AttributeReplayKind.Formula).ToArray();
        Assert.Equal(new FormulaOp?[] { FormulaOp.Slot, FormulaOp.Constant, operation },
            nodes.Select(e => e.FormulaOperation));
        Assert.Equal(new int?[] { 0, 1, 2 }, nodes.Select(e => e.NodeIndex));
        Assert.Equal(1, nodes[0].RelatedSlot);
        DeferredInitialAssertions.Bits(left, nodes[2].Input); DeferredInitialAssertions.Bits(right, nodes[2].Operand);
        Assert.DoesNotContain(trace.Events, e => e.Slot == 2);
    }

    [Theory]
    [InlineData(FormulaOp.Divide, "divide", 2.0, 0.0, false,
        AttributeFault.DivideByZero, "DOGMA_DIVIDE_BY_ZERO")]
    [InlineData(FormulaOp.Multiply, "multiply", double.MaxValue, 2.0, false,
        AttributeFault.NonFinite, "NON_FINITE")]
    [InlineData(FormulaOp.Add, "add", -2.0, 1.0, true,
        AttributeFault.FormulaDomain, "DOGMA_FORMULA_DOMAIN")]
    public void FormulaFaultStopsBeforeLaterNodes(FormulaOp operation, string oldOperation,
        double left, double right, bool positive, AttributeFault fault, string code)
    {
        var fixture = Formula(operation, oldOperation, left, right, positive, true);
        Assert.Equal(code, Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 0);
        Assert.Equal(fault, trace.Slots[0].Fault); Assert.Null(trace.Slots[0].Value);
        var nodes = trace.Events.Where(e => e.Kind == AttributeReplayKind.Formula).ToArray();
        Assert.Equal(3, nodes.Length); Assert.Equal(fault, nodes[2].Fault);
        Assert.DoesNotContain(trace.Events, e => e.Kind == AttributeReplayKind.Apply);
    }

    [Theory]
    [InlineData(0.0, 2.0, 4.0)] [InlineData(10.0, 2.0, 4.0)] [InlineData(-0.0, +0.0, +0.0)]
    public void BoundsReadAndClampStepsMatchFrozen64Bits(double baseline, double lower, double upper)
    {
        var fixture = Bounds(baseline, lower, upper);
        var expected = new DogmaEvaluator(fixture.Graph).Evaluate("ship", 1);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 2, 0);
        DeferredInitialAssertions.Bits(expected.Value, trace.Slots[0].Value);
        var actions = trace.Events.Where(e => e.Slot == 0).ToArray();
        Assert.Equal(new[] { AttributeReplayKind.SlotStart, AttributeReplayKind.LowerRead,
            AttributeReplayKind.UpperRead, AttributeReplayKind.BoundRangeCheck,
            AttributeReplayKind.LowerApply, AttributeReplayKind.UpperApply, AttributeReplayKind.SlotEnd },
            actions.Select(e => e.Kind));
        Assert.Equal(2, expected.Steps.Count);
        for (var i = 0; i < 2; i++)
        {
            DeferredInitialAssertions.Bits(expected.Steps[i].Before, actions[i + 4].Input);
            DeferredInitialAssertions.Bits(expected.Steps[i].After, actions[i + 4].Result);
        }
    }

    [Fact]
    public void SelectedBoundRangeFaultHasNoClamp()
    {
        var fixture = Bounds(1, 4, 2);
        Assert.Equal("DOGMA_BOUND_RANGE", Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 2, 0);
        Assert.Equal(AttributeFault.BoundRange, trace.Slots[0].Fault);
        Assert.Equal(AttributeFault.BoundRange,
            Assert.Single(trace.Events, e => e.Kind == AttributeReplayKind.BoundRangeCheck).Fault);
        Assert.DoesNotContain(trace.Events,
            e => e.Kind is AttributeReplayKind.LowerApply or AttributeReplayKind.UpperApply);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void FaultedBoundStopsAtOriginalRead(bool lowerMissing)
    {
        var fixture = new OracleCase(); fixture.Slot(1);
        fixture.Slot(2, hasBase: !lowerMissing); fixture.Slot(4, hasBase: lowerMissing);
        fixture.Builder.SetBounds(0, 1, 2);
        fixture.Graph.Definitions[1] = fixture.Graph.Definitions[1] with { MinAttributeId = 2, MaxAttributeId = 3 };
        Assert.Equal("DOGMA_DEFAULT_MISSING", Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var trace = DeferredInitialAssertions.Check(fixture.Builder.Build().Program!, 1, 2, 0);
        var actions = trace.Events.Where(e => e.Slot == 0).ToArray();
        Assert.Equal(lowerMissing ? 3 : 4, actions.Length);
        Assert.Equal(lowerMissing ? AttributeReplayKind.LowerRead : AttributeReplayKind.UpperRead, actions[^2].Kind);
        Assert.Equal(AttributeFault.DefaultMissing, actions[^2].Fault);
        Assert.DoesNotContain(actions, e => e.Kind == AttributeReplayKind.BoundRangeCheck);
    }

    private static OracleCase Formula(FormulaOp operation, string oldOperation, double left,
        double right, bool positive, bool append = false)
    {
        var fixture = new OracleCase(); fixture.Slot(5); fixture.Slot(left); fixture.Slot(0, hasBase: false);
        var formula = new DogmaFormula { Operation = oldOperation, RequirePositive = positive,
            Arguments = [new() { Operation = "reference", ItemId = "ship", AttributeId = 2 },
                new() { Operation = "constant", Constant = right }] };
        var nodes = new List<FormulaNode> { new(FormulaOp.Slot, 0, 1, false),
            new(FormulaOp.Constant, right, 0, false), new(operation, 0, 0, positive) };
        if (append)
        {
            formula = new() { Operation = "add", Arguments = [formula, new()
                { Operation = "constant", Constant = 100 }] };
            nodes.Add(new(FormulaOp.Constant, 100, 0, false)); nodes.Add(new(FormulaOp.Add, 0, 0, false));
        }
        fixture.Graph.Modifiers.Add(new("formula", "ship", 2, "ship", 1, 2, false, 0, Formula: formula));
        fixture.Builder.AddFormulaModifier(0, "formula", ModifierOperation.ModAdd, false, 0, nodes);
        return fixture;
    }

    private static OracleCase Bounds(double baseline, double lower, double upper)
    {
        var fixture = new OracleCase(); fixture.Slot(baseline); fixture.Slot(lower); fixture.Slot(upper);
        fixture.Builder.SetBounds(0, 1, 2);
        fixture.Graph.Definitions[1] = fixture.Graph.Definitions[1] with { MinAttributeId = 2, MaxAttributeId = 3 };
        return fixture;
    }
}
