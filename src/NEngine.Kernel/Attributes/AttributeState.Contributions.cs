using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Attributes;

public sealed partial class AttributeState
{
    /// <summary>Cold, read-only contribution of a live dynamic modifier before attribute bounds.
    /// Multiplicative operations return the applied fractional change; additive operations return the delta.
    /// Assignments return the assigned value. Uses actual static/dynamic competition and tie ordering.</summary>
    public double DynamicMagnitude(DynamicModifierHandle handle)
    {
        Invariant.Check(IsDynamicAlive(handle), "dynamic modifier handle expired");
        var entry = dynamicPool[handle.Index];
        _ = Get(entry.Slot); // Requires settled, non-faulted state, just like an ordinary attribute read.
        var def = program.Slots[entry.Slot];
        var fault = Collect(entry.Slot, def, out var count);
        Invariant.Check(fault == AttributeFault.None, "settled sources must remain valid");
        for (var i = 0; i < count; i++) scratch.Penalty[i] = 1;
        if (!def.Stackable)
        {
            fault = RankPenalties(count);
            Invariant.Check(fault == AttributeFault.None, "settled factors must remain valid");
        }
        var index = -1;
        for (var i = 0; i < count; i++)
            if (scratch.Order[i] == entry.Order) { index = i; break; }
        Invariant.Check(index >= 0, "live dynamic modifier must be collected");
        if (entry.Operation is ModifierOperation.ModAdd or ModifierOperation.PreAssign
            or ModifierOperation.PostAssign) return entry.Value;
        if (entry.Operation == ModifierOperation.ModSubtract) return -entry.Value;
        fault = Factor(entry.Operation, entry.Value, out var factor);
        Invariant.Check(fault == AttributeFault.None, "settled modifier factor must remain valid");
        return (factor - 1) * scratch.Penalty[index];
    }
}
