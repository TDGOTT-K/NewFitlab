using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Drones;

public readonly record struct DroneRow(DroneStatus Status, Vec3 DesiredVelocity, long AnchorUs,
    long ReadyAtUs, long Activations);

internal sealed class DroneCodec : IRowCodec<DroneRow>
{
    public void Write(StateWriter writer, in DroneRow row)
    {
        writer.Int32((int)row.Status);
        writer.Double(row.DesiredVelocity.X); writer.Double(row.DesiredVelocity.Y);
        writer.Double(row.DesiredVelocity.Z);
        writer.Int64(row.AnchorUs); writer.Int64(row.ReadyAtUs); writer.Int64(row.Activations);
    }
}

public sealed class DroneApi(ITableView<DroneRow> rows)
{
    public DroneRow Read(EntityId drone) => rows.Read(drone);
    public bool InSpace(EntityId drone) => rows.Read(drone).Status != DroneStatus.InBay;
}
