namespace NEngine.Kernel.Attributes;

/// <summary>Dogma modifier operation codes (same numbering as SDE / the old engine).</summary>
public enum ModifierOperation : sbyte
{
    PreAssign = -1,
    PreMultiply = 0,
    PreDivide = 1,
    ModAdd = 2,
    ModSubtract = 3,
    PostMultiply = 4,
    PostDivide = 5,
    PostPercent = 6,
    PostAssign = 7,
}

/// <summary>Where a modifier takes its source value from.</summary>
public enum ModifierSourceKind : byte
{
    /// <summary>The current value of another slot of the same program.</summary>
    Slot = 0,

    /// <summary>A formula over slots and constants (see <see cref="FormulaNode"/>).</summary>
    Formula = 1,

    /// <summary>A constant compiled into the program.</summary>
    Constant = 2,
}

/// <summary>Formula node operations, evaluated in postfix order.</summary>
public enum FormulaOp : byte
{
    Constant = 0,
    Slot = 1,
    Add = 2,
    Multiply = 3,
    Divide = 4,
    Minimum = 5,
    Maximum = 6,
}

/// <summary>
/// One postfix formula node. <see cref="RequirePositive"/> applies to the node's result (old engine semantics).
/// </summary>
public readonly record struct FormulaNode(FormulaOp Op, double Constant, int Slot, bool RequirePositive);

/// <summary>
/// A compiled modifier. Immutable; owned by an <see cref="AttributeProgram"/>.
/// <see cref="Order"/> reproduces the old engine's ordinal modifier-id order within one target slot:
/// static modifiers use <c>(2*idRank+1) &lt;&lt; 24</c>; dynamic modifiers get keys that interleave by id.
/// <see cref="Guard"/>: 0 = always active; g &gt; 0 = active while guard bit g-1 is set; g &lt; 0 = while bit -g-1
/// is clear.
/// </summary>
public readonly record struct CompiledModifier(
    ModifierOperation Operation,
    bool PenaltyEligible,
    int PenaltyGroup,
    long Order,
    ModifierSourceKind SourceKind,
    int Source,
    int SourceLength,
    double Constant,
    int Guard);

/// <summary>A compiled attribute slot: one (item, attribute) pair.</summary>
public readonly record struct SlotDefinition(
    double BaseValue,
    bool HasBase,
    bool Stackable,
    int LowerBoundSlot,
    int UpperBoundSlot,
    int FirstModifier,
    int ModifierCount);

/// <summary>
/// Why a slot could not be computed (old engine EngineException codes). A faulted slot propagates its fault to
/// dependents. Reading a faulted slot from rule code aborts the run deterministically (<see
/// cref="AttributeFaultException"/>).
/// </summary>
public enum AttributeFault : byte
{
    None = 0,
    DefaultMissing,
    NonFinite,
    DivideByZero,
    AssignmentConflict,
    BoundRange,
    FormulaDomain,
}
