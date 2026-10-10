using NEngine.Kernel.Attributes;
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

internal readonly record struct DisruptionHandles(DynamicModifierHandle Tracking, DynamicModifierHandle Optimal,
    DynamicModifierHandle Falloff);

internal sealed class DisruptionHandleCodec : IRowCodec<DisruptionHandles>
{
    public void Write(StateWriter writer, in DisruptionHandles row)
    {
        writer.Int32(row.Tracking.Index); writer.Int64(row.Tracking.Generation);
        writer.Int32(row.Optimal.Index); writer.Int64(row.Optimal.Generation);
        writer.Int32(row.Falloff.Index); writer.Int64(row.Falloff.Generation);
    }
}

public sealed class DisruptionApi(CombatDefinition definition, ITableView<DisruptionRow> rows,
    IAttributeView attributes)
{
    public DisruptionRow Read(EntityId entity) => rows.Read(entity);

    public double Attribute(EntityId turret, int slot) =>
        attributes.Get(definition.Ship(definition.ModuleOf(turret).Ship), slot);
}
