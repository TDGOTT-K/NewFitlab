using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Web;

public sealed record WebReceiver(AttributeProgram Program, int SpeedSlot, double FittedMaxSpeed);

public readonly record struct WebRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long StartedAtUs, long ExpiresAtUs, bool EffectActive, TimerHandle Activation, TimerHandle Expiry);

internal sealed class WebCodec : IRowCodec<WebRow>
{
    public void Write(StateWriter writer, in WebRow row)
    {
        writer.Int32(row.Active ? 1 : 0); writer.Int64(row.ReadyAtUs); writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations); writer.Int64(row.StartedAtUs); writer.Int64(row.ExpiresAtUs);
        writer.Int32(row.EffectActive ? 1 : 0);
        writer.Int32(row.Activation.Slot); writer.Int64(row.Activation.Generation);
        writer.Int32(row.Expiry.Slot); writer.Int64(row.Expiry.Generation);
    }
}

internal sealed class WebHandleCodec : IRowCodec<DynamicModifierHandle>
{
    public void Write(StateWriter writer, in DynamicModifierHandle row)
    {
        writer.Int32(row.Index); writer.Int64(row.Generation);
    }
}

public sealed class WebApi(CombatDefinition definition, ITableView<WebRow> rows, IAttributeView attributes)
{
    public WebRow Read(EntityId module) => rows.Read(module);
    public double MaxSpeed(EntityId ship) =>
        attributes.Get(ship, definition.Ships[definition.ShipOrdinal(ship)].WebReceiver!.SpeedSlot);
}
