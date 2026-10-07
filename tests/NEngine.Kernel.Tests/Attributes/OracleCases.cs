using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Kernel.Tests.Attributes;

internal sealed class OracleCase
{
    public DogmaGraph Graph { get; } = new();
    public AttributeProgramBuilder Builder { get; } = new();
    private readonly DogmaItem item = new() { Id = "ship", OwnerId = "owner", ShipId = "ship" };

    public OracleCase() => Graph.Items.Add(item);

    public int Slot(double value, bool stackable = true, bool hasBase = true)
    {
        var slot = Builder.AddSlot(value, hasBase, stackable);
        var id = slot + 1;
        Graph.Definitions.Add(id, new DogmaAttribute(id, "a" + id, null, hasBase ? value : null, stackable));
        if (hasBase) item.Attributes.Add(id, new DogmaValue(value, "fixture"));
        return slot;
    }

    public void Modifier(string id, int target, int source, int operation, bool penalty = false,
        string group = "default", int groupId = 0, int guard = 0)
    {
        Graph.Modifiers.Add(new DogmaModifier(id, "ship", source + 1, "ship", target + 1,
            operation, penalty, 0, group));
        Builder.AddSlotModifier(target, id, (ModifierOperation)operation, penalty, groupId, source, guard);
    }

    public double Expected(int slot) => new DogmaEvaluator(Graph).Evaluate("ship", slot + 1).Value;
    public AttributeState Actual() => new(Builder.Build().Program!);
}
