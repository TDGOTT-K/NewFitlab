using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Painter;

public readonly record struct PainterRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long StartedAtUs, long ExpiresAtUs, bool EffectActive, TimerHandle Activation, TimerHandle Expiry);

internal sealed class PainterCodec : IRowCodec<PainterRow>
{
    public void Write(StateWriter writer, in PainterRow row)
    {
        writer.Int32(row.Active ? 1 : 0); writer.Int64(row.ReadyAtUs); writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations); writer.Int64(row.StartedAtUs); writer.Int64(row.ExpiresAtUs);
        writer.Int32(row.EffectActive ? 1 : 0);
        writer.Int32(row.Activation.Slot); writer.Int64(row.Activation.Generation);
        writer.Int32(row.Expiry.Slot); writer.Int64(row.Expiry.Generation);
    }
}

public sealed class PainterApi(ITableView<PainterRow> rows)
{
    public PainterRow Read(EntityId module) => rows.Read(module);
}
