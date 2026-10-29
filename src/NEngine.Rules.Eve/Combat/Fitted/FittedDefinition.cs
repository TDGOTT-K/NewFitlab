using NEngine.Kernel.Attributes;

namespace NEngine.Rules.Eve.Combat.Fitted;

/// <summary>One admitted Dogma program per hull. A -1 capability slot retains its legacy scalar input.</summary>
public sealed record FittedDefinition(AttributeProgram Program, int SpeedSlot, int InertiaSlot, int MassSlot,
    int RangeSlot, int ScanSlot, int SignatureSlot, int WarpSlot)
{
    // Admission capacity owns allocation/initial roster only; requests use the settled count slots.
    internal double LockStorageCapacity { get; init; } = 4;
    internal int HullLockCountSlot { get; init; } = -1;
    internal int CharacterLockCountSlot { get; init; } = -1;

    // Hull 2116 is a capability of the compiled receiver program, not a cached fit result.
    // Only scalar fixtures or unrelated fitting families may leave this capability unbound.
    // Assistance admission requires the slot even when its SDE default is not declared on the hull.
    internal int AssistanceImpedanceSlot { get; init; } = -1;
    internal int WarpBaseSpeedSlot { get; init; } = -1;
    internal int WarpMultiplierSlot { get; init; } = -1;
    internal int WarpCostSlot { get; init; } = -1;
    internal bool[]? InitialGuards { get; init; }
    public ThermalDefinition? Thermal { get; internal init; }
    internal LiveSourceSlots? Hull { get; init; }
    internal bool DefenseCapacityChanges { get; init; }
}
