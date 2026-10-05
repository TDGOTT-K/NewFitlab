namespace NEngine.Kernel.Attributes;

/// <summary>
/// Thrown when rule code reads a faulted slot. This is a rule data fault (old engine EngineException with the
/// same code): it deterministically aborts the run and is never caught inside the kernel or rule modules.
/// Rule code that needs the fault as a rule result calls <see cref="AttributeState.FaultOf"/> instead.
/// </summary>
public sealed class AttributeFaultException(int slot, AttributeFault fault)
    : Exception($"Attribute slot {slot} faulted: {fault}")
{
    public int Slot { get; } = slot;

    public AttributeFault Fault { get; } = fault;
}
