using System.Reflection;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;

internal static class CanonicalProbe
{
    internal static AttributeProgram Small()
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(-0.0, true, true);
        builder.AddSlot(2, true, false);
        builder.SetBounds(0, -1, 1);
        builder.AddConstantModifier(0, "\0Ω\ud800😀", ModifierOperation.ModAdd, true, 17, 1, 1);
        builder.AddSlotModifier(0, "slot", ModifierOperation.ModAdd, false, 0, 1, -1);
        builder.AddFormulaModifier(0, "formula", ModifierOperation.ModAdd, false, 0,
            [new(FormulaOp.Constant, BitConverter.Int64BitsToDouble(1), -1, false)], 1);
        return builder.Build().Program!;
    }

    internal static string Hash(AttributeState state)
    {
        using var writer = new StateWriter();
        state.WriteState(writer);
        return writer.Finish();
    }

    private static T Get<T>(AttributeProgram program, string name) =>
        (T)typeof(AttributeProgram).GetProperty(
            name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(program)!;

    internal static object Counts(AttributeProgram program)
    {
        var slots = Get<SlotDefinition[]>(program, "Slots");
        var ids = Get<string[]>(program, "ModifierIds");
        var formulas = Get<FormulaNode[]>(program, "FormulaNodes");
        return new
        {
            slots = slots.Length, modifiers = ids.Length, utf16CodeUnits = ids.Sum(x => x.Length),
            formulas = formulas.Length, fieldWrites = 5 + slots.Length * 7 + ids.Length * 10
                + ids.Sum(x => x.Length) + formulas.Length * 4 };
    }

    // Independent baseline stream: BinaryWriter's primitive little-endian writes, not cached encoder calls.
    internal static byte[] Bytes(AttributeProgram program)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var slots = Get<SlotDefinition[]>(program, "Slots");
        var modifiers = Get<CompiledModifier[]>(program, "Modifiers");
        var ids = Get<string[]>(program, "ModifierIds");
        var formulas = Get<FormulaNode[]>(program, "FormulaNodes");
        writer.Write(1); writer.Write(slots.Length); writer.Write(program.GuardCount);
        foreach (var slot in slots)
        {
            writer.Write(slot.BaseValue); writer.Write(slot.HasBase ? 1 : 0); writer.Write(slot.Stackable ? 1 : 0);
            writer.Write(slot.LowerBoundSlot); writer.Write(slot.UpperBoundSlot);
            writer.Write(slot.FirstModifier); writer.Write(slot.ModifierCount);
        }
        writer.Write(modifiers.Length);
        for (var i = 0; i < modifiers.Length; i++)
        {
            var m = modifiers[i];
            writer.Write(ids[i].Length);
            foreach (var c in ids[i]) writer.Write((int)c);
            writer.Write((int)m.Operation); writer.Write(m.PenaltyEligible ? 1 : 0);
            writer.Write(m.PenaltyGroup);
            writer.Write(m.Order); writer.Write((int)m.SourceKind);
            writer.Write(m.Source); writer.Write(m.SourceLength);
            writer.Write(m.Constant); writer.Write(m.Guard);
        }
        writer.Write(formulas.Length);
        foreach (var f in formulas)
        {
            writer.Write((int)f.Op); writer.Write(f.Constant); writer.Write(f.Slot);
            writer.Write(f.RequirePositive ? 1 : 0);
        }
        return stream.ToArray();
    }
}
