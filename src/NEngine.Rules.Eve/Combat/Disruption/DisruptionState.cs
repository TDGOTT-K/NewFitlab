using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Disruption;

public readonly record struct DisruptionRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long ExpiresAtUs, bool EffectActive, TimerHandle Activation, TimerHandle Expiry);

internal sealed class DisruptionCodec : IRowCodec<DisruptionRow>
{
    public void Write(StateWriter writer, in DisruptionRow row)
    {
        writer.Int32(row.Active ? 1 : 0); writer.Int64(row.ReadyAtUs); writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations); writer.Int64(row.ExpiresAtUs); writer.Int32(row.EffectActive ? 1 : 0);
        writer.Int32(row.Activation.Slot); writer.Int64(row.Activation.Generation);
        writer.Int32(row.Expiry.Slot); writer.Int64(row.Expiry.Generation);
    }
}

public sealed class DisruptionApi(ITableView<DisruptionRow> rows)
{
    public DisruptionRow Read(EntityId entity) => rows.Read(entity);
}
