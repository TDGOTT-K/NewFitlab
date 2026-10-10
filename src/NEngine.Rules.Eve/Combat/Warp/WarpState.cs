using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Warp;

public readonly record struct WarpRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long ExpiresAtUs, bool EffectActive, TimerHandle Activation, TimerHandle Expiry, DynamicModifierHandle Strength);

internal sealed class WarpCodec : IRowCodec<WarpRow>
{
    public void Write(StateWriter writer, in WarpRow row)
    {
        writer.Int32(row.Active ? 1 : 0); writer.Int64(row.ReadyAtUs); writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations); writer.Int64(row.ExpiresAtUs); writer.Int32(row.EffectActive ? 1 : 0);
        writer.Int32(row.Activation.Slot); writer.Int64(row.Activation.Generation);
        writer.Int32(row.Expiry.Slot); writer.Int64(row.Expiry.Generation);
        writer.Int32(row.Strength.Index); writer.Int64(row.Strength.Generation);
    }
}

/// <summary>Actual settled recipient status, without introducing a warp travel system.</summary>
public sealed class WarpApi(CombatDefinition definition, ITableView<WarpRow> rows, IAttributeView attributes)
{
    public WarpRow Read(EntityId module) => rows.Read(module);
    public double Status(EntityId ship) => attributes.Get(ship,
        definition.Ships[definition.ShipOrdinal(ship)].WarpStatusSlot);
}
