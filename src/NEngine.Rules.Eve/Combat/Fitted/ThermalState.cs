using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

public readonly record struct ThermalRow(double Hitpoints, long BurnedAtUs, bool Requested, bool Applied,
    long DueUs, long Ordinal, bool PaidHot);
public readonly record struct RackHeatRow(long TimeUs, double Fraction, double Generation, double Dissipation)
{
    public double At(long timeUs)
    {
        var elapsed = (timeUs - TimeUs) / 1e6;
        var x = elapsed * Generation;
        var increase = x < 1e-5 ? x * (1 - x * (0.5 - x * (1.0 / 6 - x / 24))) : 1 - DetMath.Exp(-x);
        return Generation > 0 ? Fraction + (1 - Fraction) * increase
            : Fraction * DetMath.Exp(-elapsed * Dissipation);
    }
}

internal sealed class ThermalCodec : IRowCodec<ThermalRow>
{
    public void Write(StateWriter writer, in ThermalRow row)
    {
        writer.Double(row.Hitpoints); writer.Int64(row.BurnedAtUs);
        writer.Int32(row.Requested ? 1 : 0); writer.Int32(row.Applied ? 1 : 0);
        writer.Int64(row.DueUs); writer.Int64(row.Ordinal); writer.Int32(row.PaidHot ? 1 : 0);
    }
}
internal sealed class RackHeatCodec : IRowCodec<RackHeatRow>
{
    public void Write(StateWriter writer, in RackHeatRow row)
    {
        writer.Int64(row.TimeUs); writer.Double(row.Fraction);
        writer.Double(row.Generation); writer.Double(row.Dissipation);
    }
}

public sealed class ThermalApi
{
    private readonly CombatDefinition definition;
    private readonly ITableView<ThermalRow>[] rows;
    private readonly ITableView<RackHeatRow>[] racks;
    internal ThermalApi(CombatDefinition definition, ITableView<ThermalRow>[] rows,
        ITableView<RackHeatRow>[] racks) { this.definition = definition; this.rows = rows; this.racks = racks; }
    public bool Supported(EntityId ship) => definition.Body(ship.Index).Fitted?.Thermal is not null;
    public ThermalRow Read(EntityId ship, int member) => rows[member].Read(ship);
    public RackHeatRow Rack(EntityId ship, int rack) => racks[rack].Read(ship);
    public bool Burned(EntityId module)
    {
        var fitted = definition.ModuleOf(module);
        return fitted.ThermalMember >= 0 && Read(definition.Ship(fitted.Ship), fitted.ThermalMember).BurnedAtUs >= 0;
    }
    public bool CanOverload(EntityId module)
    {
        var fitted = definition.ModuleOf(module);
        return fitted.ThermalMember >= 0 && definition.Ships[fitted.Ship].Fitted!.Thermal!
            .Members[fitted.ThermalMember] is { Online: true, CanOverload: true } && fitted.LiveWeapon is not null;
    }
}
