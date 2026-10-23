using NEngine.Kernel.Runtime;

namespace NEngine.Kernel.Attributes;

public sealed partial class AttributeProgram
{
    internal void WriteState(StateWriter writer)
    {
        writer.Bytes(CanonicalState);
    }
}
