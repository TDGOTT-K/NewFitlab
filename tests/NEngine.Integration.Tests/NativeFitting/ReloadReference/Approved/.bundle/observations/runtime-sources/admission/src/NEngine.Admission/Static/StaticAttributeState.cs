using System;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.Static;

public sealed class StaticAttributeState
{
    private readonly AdmittedStaticQuery owner;

    internal StaticAttributeState(AdmittedStaticQuery owner, AttributeState? core)
    {
        this.owner = owner;
        Core = core;
    }

    internal AdmittedStaticQuery Owner => owner;
    internal AttributeState? Core { get; }

    public bool TrySetBase(string itemId, int attributeId, double value)
    {
        if (Core is null || !owner.TrySlot(new(itemId, attributeId), out var slot)) return false;
        Core.SetBase(slot, value);
        return true;
    }

    public bool TrySetBase(StaticAttributeQuery query, double value) =>
        TrySetBase(query.ItemId, query.AttributeId, value);

    public void Settle() => Core?.Settle();
}
