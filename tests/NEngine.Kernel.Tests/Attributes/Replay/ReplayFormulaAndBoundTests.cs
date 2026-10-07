using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes.Replay;

public sealed class ReplayFormulaAndBoundTests
{
    [Theory]
    [InlineData(FormulaOp.Add, "add", 2.0, 3.0)]
    [InlineData(FormulaOp.Multiply, "multiply", 2.0, 3.0)]
    [InlineData(FormulaOp.Divide, "divide", 2.0, 3.0)]
    [InlineData(FormulaOp.Minimum, "minimum", -0.0, +0.0)]
    [InlineData(FormulaOp.Maximum, "maximum", -0.0, +0.0)]
    public void FormulaActualNodeOperandsAndApplicationMatchFrozen(FormulaOp operation, string oldOperation,
        double left, double right)
    {
        var fixture = FormulaFixture(operation, oldOperation, left, right, false);
        var expected = new DogmaEvaluator(fixture.Graph).Evaluate("ship", 1);
        var replay = ReplayOracleTests.EqualOrdinary(fixture.Builder.Build().Program!);
        var nodes = replay.Events.Where(e => e.Slot == 0 && e.Kind == AttributeReplayKind.Formula).ToArray();
        Assert.Equal(new FormulaOp?[] { FormulaOp.Slot, FormulaOp.Constant, operation },
            nodes.Select(e => e.FormulaOperation));
        Assert.Equal(new int?[] { 0, 1, 2 }, nodes.Select(e => e.NodeIndex));
        Assert.Equal(1, nodes[0].RelatedSlot); ReplayOracleTests.Bits(left, nodes[0].Result);
        ReplayOracleTests.Bits(right, nodes[1].Result);
        ReplayOracleTests.Bits(left, nodes[2].Input); ReplayOracleTests.Bits(right, nodes[2].Operand);
        var step = Assert.Single(expected.Steps);
        ReplayOracleTests.Bits(step.SourceValue, nodes[2].Result);
        var application = Assert.Single(replay.Events, e => e.Slot == 0 && e.Kind == AttributeReplayKind.Apply);
        ReplayOracleTests.Bits(step.Before, application.Input); ReplayOracleTests.Bits(step.After, application.Result);
        ReplayOracleTests.Bits(expected.Value, replay.Slots[0].Value);
    }

    [Theory]
    [InlineData(FormulaOp.Divide, "divide", 2.0, 0.0, false,
        AttributeFault.DivideByZero, "DOGMA_DIVIDE_BY_ZERO")]
    [InlineData(FormulaOp.Multiply, "multiply", double.MaxValue, 2.0, false,
        AttributeFault.NonFinite, "NON_FINITE")]
    [InlineData(FormulaOp.Add, "add", -2.0, 1.0, true,
        AttributeFault.FormulaDomain, "DOGMA_FORMULA_DOMAIN")]
    public void FormulaFaultRecordsAttemptAndNeverLaterNodes(FormulaOp operation, string oldOperation,
        double left, double right, bool positive, AttributeFault fault, string code)
    {
        var fixture = FormulaFixture(operation, oldOperation, left, right, positive, true);
        Assert.Equal(code, Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var replay = ReplayOracleTests.EqualOrdinary(fixture.Builder.Build().Program!);
        var nodes = replay.Events.Where(e => e.Slot == 0 && e.Kind == AttributeReplayKind.Formula).ToArray();
        Assert.Equal(3, nodes.Length); Assert.Equal(fault, nodes[2].Fault);
        if (fault == AttributeFault.DivideByZero) Assert.Null(nodes[2].Result);
        else ReplayOracleTests.Bits(fault == AttributeFault.NonFinite ? double.PositiveInfinity : -1, nodes[2].Result);
        Assert.DoesNotContain(replay.Events, e => e.Slot == 0 && e.Kind == AttributeReplayKind.Apply);
        Assert.Equal(fault, replay.Slots[0].Fault); Assert.Null(replay.Slots[0].Value);
    }

    [Fact]
    public void MissingFormulaReferenceStopsBeforeLaterConstant()
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(1, true, true); builder.AddSlot(0, false, true);
        builder.AddFormulaModifier(0, "formula", ModifierOperation.ModAdd, false, 0,
            [new(FormulaOp.Slot, 0, 1, false), new(FormulaOp.Constant, 9, 0, false),
                new(FormulaOp.Add, 0, 0, false)]);
        var replay = ReplayOracleTests.EqualOrdinary(builder.Build().Program!);
        var node = Assert.Single(replay.Events, e => e.Slot == 0 && e.Kind == AttributeReplayKind.Formula);
        Assert.Equal(0, node.NodeIndex); Assert.Equal(1, node.RelatedSlot);
        Assert.Null(node.Result); Assert.Equal(AttributeFault.DefaultMissing, node.Fault);
    }

    [Theory]
    [InlineData(0.0, 2.0, 4.0)]
    [InlineData(10.0, 2.0, 4.0)]
    [InlineData(-0.0, +0.0, +0.0)]
    public void BoundsReadBeforeClampAndMatchFrozenSteps(double baseline, double lower, double upper)
    {
        var fixture = BoundsFixture(baseline, lower, upper);
        var expected = new DogmaEvaluator(fixture.Graph).Evaluate("ship", 1);
        var replay = ReplayOracleTests.EqualOrdinary(fixture.Builder.Build().Program!);
        var actions = replay.Events.Where(e => e.Slot == 0).ToArray();
        Assert.Equal(new[] { AttributeReplayKind.SlotStart, AttributeReplayKind.LowerRead,
            AttributeReplayKind.UpperRead, AttributeReplayKind.BoundRangeCheck,
            AttributeReplayKind.LowerApply, AttributeReplayKind.UpperApply, AttributeReplayKind.SlotEnd },
            actions.Select(e => e.Kind));
        Assert.Equal(1, actions[1].RelatedSlot); Assert.Equal(2, actions[2].RelatedSlot);
        Assert.All(actions, e => Assert.Null(e.ModifierId));
        for (var i = 0; i < 2; i++)
        {
            ReplayOracleTests.Bits(expected.Steps[i].Before, actions[i + 4].Input);
            ReplayOracleTests.Bits(expected.Steps[i].After, actions[i + 4].Result);
        }
        ReplayOracleTests.Bits(expected.Value, replay.Slots[0].Value);
    }

    [Fact]
    public void BoundRangeFaultHasNoClamp()
    {
        var fixture = BoundsFixture(1, 4, 2);
        Assert.Equal("DOGMA_BOUND_RANGE", Assert.Throws<EngineException>(() => fixture.Expected(0)).Code);
        var replay = ReplayOracleTests.EqualOrdinary(fixture.Builder.Build().Program!);
        var range = Assert.Single(replay.Events, e => e.Slot == 0 &&
            e.Kind == AttributeReplayKind.BoundRangeCheck);
        Assert.Equal(AttributeFault.BoundRange, range.Fault);
        Assert.DoesNotContain(replay.Events, e => e.Slot == 0 &&
            e.Kind is AttributeReplayKind.LowerApply or AttributeReplayKind.UpperApply);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void BoundSourceFaultStopsAtTheActualRead(bool lowerMissing)
    {
        var builder = new AttributeProgramBuilder(); builder.AddSlot(1, true, true);
        builder.AddSlot(2, !lowerMissing, true); builder.AddSlot(4, lowerMissing, true);
        builder.SetBounds(0, 1, 2);
        var replay = ReplayOracleTests.EqualOrdinary(builder.Build().Program!);
        var actions = replay.Events.Where(e => e.Slot == 0).ToArray();
        Assert.Equal(lowerMissing ? 3 : 4, actions.Length);
        Assert.Equal(lowerMissing ? AttributeReplayKind.LowerRead : AttributeReplayKind.UpperRead,
            actions[^2].Kind);
        Assert.Equal(AttributeFault.DefaultMissing, actions[^2].Fault); Assert.Null(actions[^2].Result);
        Assert.DoesNotContain(actions, e => e.Kind == AttributeReplayKind.BoundRangeCheck);
    }

    private static OracleCase FormulaFixture(FormulaOp operation, string oldOperation, double left,
        double right, bool positive, bool append = false)
    {
        var fixture = new OracleCase(); var target = fixture.Slot(5); var source = fixture.Slot(left);
        var formula = new DogmaFormula { Operation = oldOperation, RequirePositive = positive,
            Arguments = [new() { Operation = "reference", ItemId = "ship", AttributeId = source + 1 },
                new() { Operation = "constant", Constant = right }] };
        var nodes = new List<FormulaNode> { new(FormulaOp.Slot, 0, source, false),
            new(FormulaOp.Constant, right, 0, false), new(operation, 0, 0, positive) };
        if (append)
        {
            formula = new() { Operation = "add", Arguments = [formula, new()
                { Operation = "constant", Constant = 100 }] };
            nodes.Add(new(FormulaOp.Constant, 100, 0, false)); nodes.Add(new(FormulaOp.Add, 0, 0, false));
        }
        fixture.Graph.Modifiers.Add(new("formula", "ship", source + 1, "ship", target + 1,
            2, false, 0, Formula: formula));
        fixture.Builder.AddFormulaModifier(target, "formula", ModifierOperation.ModAdd, false, 0, nodes);
        return fixture;
    }

    private static OracleCase BoundsFixture(double baseline, double lower, double upper)
    {
        var fixture = new OracleCase(); fixture.Slot(baseline); fixture.Slot(lower); fixture.Slot(upper);
        fixture.Builder.SetBounds(0, 1, 2);
        fixture.Graph.Definitions[1] = fixture.Graph.Definitions[1] with { MinAttributeId = 2, MaxAttributeId = 3 };
        return fixture;
    }
}
