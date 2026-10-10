using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Warp;

public readonly record struct WarpRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long ExpiresAtUs, bool EffectActive, TimerHandle Activation, TimerHandle Expiry);

internal sealed class WarpCodec : IRowCodec<WarpRow>
{
    public void Write(StateWriter writer, in WarpRow row)
    {
        writer.Int32(row.Active ? 1 : 0); writer.Int64(row.ReadyAtUs); writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations); writer.Int64(row.ExpiresAtUs); writer.Int32(row.EffectActive ? 1 : 0);
        writer.Int32(row.Activation.Slot); writer.Int64(row.Activation.Generation);
        writer.Int32(row.Expiry.Slot); writer.Int64(row.Expiry.Generation);
    }
}

/// <summary>Effect lifecycle only, without introducing a warp travel system.</summary>
public sealed class WarpApi(ITableView<WarpRow> rows)
{
    public WarpRow Read(EntityId module) => rows.Read(module);
}
