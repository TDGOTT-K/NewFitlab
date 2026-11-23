using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Input-order admission for boosters within the approved explicit SDE slot boundary.</summary>
internal sealed class FitBoosterSlots
{
    private const int CategoryImplant = 20, BoosterGroup = 303, Boosterness = 1087, LastSlot = 3;
    private readonly int[] occupants = new int[LastSlot + 1];

    public FitBoosterSlots() => Array.Fill(occupants, -1);

    /// <summary>
    /// SDE 3503375: boosterness (1087), default 0, unit 136, display name "Booster Slot".
    /// Declaring types are category 20 / group 303; declarations do not distinguish event types.
    /// Issue #100 approves explicit integral slots 1..3, including event types declaring those slots.
    /// Names, publication state, skills, effects and attribute defaults do not determine occupancy.
    /// Pyfa v2.68.0 Booster reads explicit boosterness; HandledBoosterList.append retains the first
    /// occupant. Frozen legacy EveBoosters.Slot uses category 20 / group 303 and explicit 1087;
    /// EveFitting reports BOOSTER_SLOT_OCCUPIED with separate booster and implant occupancy sets.
    /// Both upstream ranges extend beyond this approved boundary; neither supplies an event discriminator.
    /// Conflicts are excluded here before instance creation, as required by FitIssues Error semantics.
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

        // Report original input identities even when earlier conflicts have been excluded.
        issues.Add(new(IssueSeverity.Error, "BOOSTER_SLOT_OCCUPIED", $"booster:{inputIndex}",
            FormattableString.Invariant($"booster {typeId}: slot {slot} already occupied by booster:{first}")));
        return false;
    }

    internal static int DeclaredSlot(StaticData data, int typeId)
    {
        if (typeId < 0) return 0;
        ref readonly var type = ref data.Type(typeId);
        if (type.CategoryId != CategoryImplant || type.GroupId != BoosterGroup
            || !data.TryGetTypeAttribute(type, Boosterness, out var slot))
            return 0;
        // Slots 4 and above retain existing behavior and are outside issue #100's approved scope.
        if (slot is not (>= 1 and <= LastSlot)) return 0;
        return slot == (int)slot ? (int)slot : 0;
    }
}
