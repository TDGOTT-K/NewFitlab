using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Capacitor;

internal readonly record struct StoppedRecharge(bool Stopped);

internal sealed class StoppedRechargeCodec : IRowCodec<StoppedRecharge>
{
    public void Write(StateWriter writer, in StoppedRecharge row) => writer.Int32(row.Stopped ? 1 : 0);
}
