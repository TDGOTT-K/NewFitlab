using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

internal static class EvePropulsionExpansion
{
    // The trusted factory receives the exact cold-bound module/ship; no values are precomputed here.
    internal static List<EveDeclarativeEdge> Edges(EveFitInstance module, EveFitInstance ship, int effect)
    {
        var prefix = module.Id + "." + effect;
        var formula = Op(FormulaOp.Add, Constant(1), Op(FormulaOp.Divide,
            Op(FormulaOp.Multiply, Slot(module.Id, 20), Slot(module.Id, 567)),
            Op(FormulaOp.Multiply, Constant(100), Slot(ship.Id, 4))));
        var edges = new List<EveDeclarativeEdge>
        {
            new(prefix + ".mass", module.Id, 796, ship.Id, 4, 2, false, effect, "default"),
            new(prefix + ".velocity", module.Id, 20, ship.Id, 37, 4, true, effect, "post_multiply")
                { BoundFormula = formula },
        };
        if (effect == 6730)
            edges.Add(new(prefix + ".signature", module.Id, 554, ship.Id, 552, 6, true, effect, "default"));
        return edges;
    }

    private static AttributeFormula Constant(double value) => new(FormulaOp.Constant, Constant: value);
    private static AttributeFormula Slot(string item, int attribute)
        => new(FormulaOp.Slot, Reference: new(item, attribute), RequirePositive: true);
    private static AttributeFormula Op(FormulaOp operation, AttributeFormula left, AttributeFormula right)
        => new(operation, Arguments: new[] { left, right });
}
