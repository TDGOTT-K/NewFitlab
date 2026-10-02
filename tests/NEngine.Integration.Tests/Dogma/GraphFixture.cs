using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Integration.Tests.Dogma;

internal sealed class GraphFixture
{
    internal DogmaGraph Oracle { get; } = new();
    internal AttributeKey Root => new("ship", 1);

    internal GraphFixture()
    {
        Oracle.Items.Add(new DogmaItem { Id = "ship", OwnerId = "owner", ShipId = "ship" });
    }

    internal void Attribute(int id, double? value, bool stackable = true, int? lower = null, int? upper = null)
    {
        Oracle.Definitions.Add(id, new DogmaAttribute(id, "a" + id, null, value, stackable)
        {
            MinAttributeId = lower, MaxAttributeId = upper
        });
    }

    internal void Modifier(string id, int source, int target, int operation, DogmaFormula? formula = null)
    {
        Oracle.Modifiers.Add(new(id, "ship", source, "ship", target, operation, true, 0, "group", formula));
    }

    internal AttributeGraph Input() => new(
        Oracle.Definitions.Values.Select(d => new AttributeDefinition(d.Id, d.DefaultValue, d.Stackable,
            d.MinAttributeId, d.MaxAttributeId)).ToArray(),
        Oracle.Items.Select(i => new AttributeItem(i.Id, i.Attributes.ToDictionary(p => p.Key, p => p.Value.Value)))
            .ToArray(),
        Oracle.Modifiers.Select(m => new AttributeModifier(m.Id, new(m.SourceId, m.SourceAttribute),
            new(m.TargetId, m.TargetAttribute), (ModifierOperation)m.Operation, m.PenaltyEligible,
            m.PenaltyGroup, m.Formula is null ? null : Formula(m.Formula))).ToArray());

    private static AttributeFormula Formula(DogmaFormula formula) => new(formula.Operation switch
    {
        "constant" => FormulaOp.Constant, "reference" => FormulaOp.Slot, "add" => FormulaOp.Add,
        "multiply" => FormulaOp.Multiply, "divide" => FormulaOp.Divide, "minimum" => FormulaOp.Minimum,
        "maximum" => FormulaOp.Maximum, _ => throw new InvalidOperationException()
    }, formula.Constant, formula.ItemId is string item ? new AttributeKey(item, formula.AttributeId!.Value) : null,
        formula.RequirePositive, formula.Arguments.Select(Formula).ToArray());

    internal static DogmaFormula Constant(double value) => new() { Operation = "constant", Constant = value };
    internal static DogmaFormula Reference(int attribute) =>
        new() { Operation = "reference", ItemId = "ship", AttributeId = attribute };
    internal static DogmaFormula Binary(string op, DogmaFormula left, DogmaFormula right) =>
        new() { Operation = op, Arguments = [left, right] };
}
