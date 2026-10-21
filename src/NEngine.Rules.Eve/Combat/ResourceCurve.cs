using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Owned previous recharge parameters, so settlement never retroactively changes an old anchor.</summary>
public readonly record struct ResourceCurve(double Capacity, double Seconds);

internal sealed class ResourceCurveCodec : IRowCodec<ResourceCurve>
{
    public void Write(StateWriter writer, in ResourceCurve row)
    { writer.Double(row.Capacity); writer.Double(row.Seconds); }
}
