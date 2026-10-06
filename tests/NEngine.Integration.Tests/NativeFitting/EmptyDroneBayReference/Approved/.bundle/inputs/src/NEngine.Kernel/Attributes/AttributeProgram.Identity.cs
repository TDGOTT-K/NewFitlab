using NEngine.Kernel.Runtime;

namespace NEngine.Kernel.Attributes;

public sealed partial class AttributeProgram
{
    internal void WriteState(StateWriter writer)
    {
        writer.Int32(1); // Program identity schema, not public checkpoint serialization.
        writer.Int32(Slots.Length);
        writer.Int32(GuardCount);
        for (var i = 0; i < Slots.Length; i++)
        {
            var slot = Slots[i];
            writer.Double(slot.BaseValue);
            writer.Int32(slot.HasBase ? 1 : 0);
            writer.Int32(slot.Stackable ? 1 : 0);
            writer.Int32(slot.LowerBoundSlot);
            writer.Int32(slot.UpperBoundSlot);
            writer.Int32(slot.FirstModifier);
            writer.Int32(slot.ModifierCount);
        }
        writer.Int32(Modifiers.Length);
        for (var i = 0; i < Modifiers.Length; i++)
        {
            var modifier = Modifiers[i];
            writer.Text(ModifierIds[i]);
            writer.Int32((int)modifier.Operation);
            writer.Int32(modifier.PenaltyEligible ? 1 : 0);
            writer.Int32(modifier.PenaltyGroup);
            writer.Int64(modifier.Order);
            writer.Int32((int)modifier.SourceKind);
            writer.Int32(modifier.Source);
            writer.Int32(modifier.SourceLength);
            writer.Double(modifier.Constant);
            writer.Int32(modifier.Guard);
        }
        writer.Int32(FormulaNodes.Length);
        for (var i = 0; i < FormulaNodes.Length; i++)
        {
            var formula = FormulaNodes[i];
            writer.Int32((int)formula.Op);
            writer.Double(formula.Constant);
            writer.Int32(formula.Slot);
            writer.Int32(formula.RequirePositive ? 1 : 0);
        }
    }
}
