using NEngine.Core.Dogma;
using NEngine.Dogma;

namespace NEngine.Integration.Tests.Dogma.Fixtures;

// Hand-authored mechanism graphs. These are deliberately separate from native EVE exports.
internal static class ControlledImportCases
{
    internal static DogmaGraph Values()
    {
        var graph = new DogmaGraph();
        Define(graph, 1, 100, stackable: false);
        Define(graph, 2, 1);
        Define(graph, 3, null);
        Define(graph, 4, 12);
        Define(graph, 5, 20);
        Define(graph, 6, 10, lower: 4, upper: 5);
        Define(graph, 7, 2);
        Define(graph, 8, -10, lower: 4);
        Define(graph, 9, 99, upper: 5);
        Define(graph, 10, -0.0);
        graph.Items.Add(Item("ship", 6));
        graph.Items.Add(Item("module-a", 7) with
        {
            Attributes = new() { [2] = new(1.3, "controlled:a"), [7] = new(4, "controlled:a") }
        });
        graph.Items.Add(Item("module-b", 7) with
        {
            Attributes = new() { [2] = new(0.7, "controlled:b"), [10] = new(0.0, "controlled:b") }
        });
        graph.Modifiers.Add(new("z", "module-a", 2, "ship", 1, 4, true, 10, "group-a"));
        graph.Modifiers.Add(new("a", "module-a", 2, "ship", 1, 4, true, 10, "group-a"));
        graph.Modifiers.Add(new("m", "module-a", 2, "ship", 1, 4, true, 10, "group-b"));
        graph.Modifiers.Add(new("n", "module-b", 2, "ship", 1, 4, true, 10, "group-a"));
        var numerator = Binary("maximum", Binary("minimum",
            Binary("add", Reference("module-a", 7), Constant(3)), Constant(10)), Constant(2));
        graph.Modifiers.Add(new("formula", "ship", 3, "ship", 6, 2, false, 20, "formula",
            Binary("divide", numerator, Binary("multiply", Constant(2), Constant(1)))));
        return graph;
    }

    internal static AttributeKey[] ValueRoots =>
    [new("module-a", 10), new("module-b", 10), new("ship", 1), new("ship", 6),
     new("ship", 8), new("ship", 9), new("module-a", 7), new("module-b", 7)];

    internal static DogmaGraph Fault(string scenario)
    {
        var graph = new DogmaGraph();
        Define(graph, 1, 1);
        Define(graph, 2, null);
        Define(graph, 3, 0);
        Define(graph, 4, -0.0);
        Define(graph, 5, 9);
        graph.Items.Add(Item("ship", 6));
        if (scenario == "source-before-conflict")
        {
            graph.Modifiers.Add(new("zero", "ship", 3, "ship", 1, 1, true, 0));
            graph.Modifiers.Add(new("missing", "ship", 2, "ship", 1, 7, true, 0));
            graph.Modifiers.Add(new("positive-zero", "ship", 3, "ship", 1, 7, true, 0));
            graph.Modifiers.Add(new("negative-zero", "ship", 4, "ship", 1, 7, true, 0));
        }
        else if (scenario == "formula-left-before-right")
            graph.Modifiers.Add(new("formula", "ship", 2, "ship", 1, 2, false, 0, "default",
                Binary("add", Constant(0) with { RequirePositive = true },
                    Binary("divide", Constant(1), Constant(0)))));
        else if (scenario == "signed-zero-assignment")
        {
            graph.Modifiers.Add(new("positive-zero", "ship", 3, "ship", 1, 7, false, 0));
            graph.Modifiers.Add(new("negative-zero", "ship", 4, "ship", 1, 7, false, 0));
        }
        else throw new ArgumentException("Unknown controlled case.", nameof(scenario));
        return graph;
    }

    private static DogmaItem Item(string id, int category) => new()
    {
        Id = id, TypeId = 100, GroupId = 10, CategoryId = category, OwnerId = "pilot", ShipId = "ship",
        LocationId = id == "ship" ? null : "ship", Online = true,
    };

    private static void Define(DogmaGraph graph, int id, double? value, bool stackable = true,
        int? lower = null, int? upper = null) =>
        graph.Definitions.Add(id, new(id, "controlled-" + id, 1, value, stackable)
            { MinAttributeId = lower, MaxAttributeId = upper });

    private static DogmaFormula Constant(double value) => new() { Operation = "constant", Constant = value };
    private static DogmaFormula Reference(string item, int attribute) =>
        new() { Operation = "reference", ItemId = item, AttributeId = attribute };
    private static DogmaFormula Binary(string operation, DogmaFormula left, DogmaFormula right) =>
        new() { Operation = operation, Arguments = [left, right] };
}
