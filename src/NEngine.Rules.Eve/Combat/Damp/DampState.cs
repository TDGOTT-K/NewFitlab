using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Damp;

public readonly record struct DampRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long StartedAtUs, long ExpiresAtUs, bool EffectActive);

internal sealed class DampCodec : IRowCodec<DampRow>
{
    public void Write(StateWriter writer, in DampRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations);
        writer.Int64(row.StartedAtUs);
        writer.Int64(row.ExpiresAtUs);
        writer.Int32(row.EffectActive ? 1 : 0);
    }
}

/// <summary>Read-only dampener lifecycle; hull capabilities are published by the fitted owner.</summary>
public sealed class DampApi(ITableView<DampRow> rows)
{
    public DampRow Read(EntityId module) => rows.Read(module);
}
