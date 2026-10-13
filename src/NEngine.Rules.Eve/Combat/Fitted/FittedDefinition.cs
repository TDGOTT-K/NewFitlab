using NEngine.Kernel.Attributes;

namespace NEngine.Rules.Eve.Combat.Fitted;

/// <summary>One admitted Dogma program per hull. A -1 capability slot retains its legacy scalar input.</summary>
public sealed record FittedDefinition(AttributeProgram Program, int SpeedSlot, int InertiaSlot, int MassSlot,
    int RangeSlot, int ScanSlot, int SignatureSlot, int WarpSlot)
{
    // Hull/character minimum compiled at admission; no runtime fit evaluation or Host state prediction.
    internal double MaxLockTargets { get; init; } = 4;
}
