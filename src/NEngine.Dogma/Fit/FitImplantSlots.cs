using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Input-order admission for conventional implants with an explicit SDE slot.</summary>
internal sealed class FitImplantSlots
{
    private const int CategoryImplant = 20, Implantness = 331, Boosterness = 1087, LastSlot = 10;
    private readonly int[] occupants = new int[LastSlot + 1];

    public FitImplantSlots() => Array.Fill(occupants, -1);

    /// <summary>
    /// SDE 3503375: implantness (331), default 0, unit 136, display name "Implant Slot".
    /// Conventional category-20 implants explicitly declare integral slots 1..10. No type declares both
    /// 331 and boosterness (1087). Outlying slots belong to unpublished QA types or the special AU-79.
    /// Frozen legacy EveImplants.Slot uses category 20, explicit 331/unit 136 and slots 1..10;
    /// EveFitting reports IMPLANT_SLOT_OCCUPIED. Pyfa v2.68.0 Implant reads explicit implantness and
    /// HandledImplantList.append rejects a later item whose slot is already occupied.
    /// Missing declarations do not occupy the default zero; special slots and boosters stay outside this rule.
    /// </summary>
    public bool Admit(StaticData data, int typeId, int inputIndex, List<FitIssue> issues)
    {
        var slot = DeclaredSlot(data, typeId);
        if (slot == 0) return true;
        var first = occupants[slot];
        if (first < 0)
        {
            occupants[slot] = inputIndex;
            return true;
        }

        // Keep the original input identities in the error; rejected inputs never allocate an instance.
        issues.Add(new(IssueSeverity.Error, "IMPLANT_SLOT_OCCUPIED", $"implant:{inputIndex}",
            FormattableString.Invariant($"implant {typeId}: slot {slot} already occupied by implant:{first}")));
        return false;
    }

    internal static int DeclaredSlot(StaticData data, int typeId)
    {
        if (typeId < 0) return 0;
        ref readonly var type = ref data.Type(typeId);
        if (type.CategoryId != CategoryImplant || data.TryGetTypeAttribute(type, Boosterness, out _)
            || !data.TryGetTypeAttribute(type, Implantness, out var slot)
            || slot is < 1 or > LastSlot)
            return 0;
        // The pinned complete data declares integral slot values. This is a bounded declaration rule,
        // not admission of all implant categories or inference from names, groups, skills or effects.
        return slot == (int)slot ? (int)slot : 0;
    }
}
