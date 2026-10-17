using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Drones;

public readonly record struct DroneRow(DroneStatus Status, Vec3 DesiredVelocity, long AnchorUs,
    long ReadyAtUs, long Activations, int Target = -1, int Task = 0, bool Active = false,
    int LockTarget = -1, long LockDueUs = 0, long MotionEpoch = 0);

internal sealed class DroneCodec(bool runtime = false) : IRowCodec<DroneRow>
{
    public void Write(StateWriter writer, in DroneRow row)
    {
        writer.Int32((int)row.Status);
        writer.Double(row.DesiredVelocity.X); writer.Double(row.DesiredVelocity.Y);
        writer.Double(row.DesiredVelocity.Z);
        writer.Int64(row.AnchorUs); writer.Int64(row.ReadyAtUs); writer.Int64(row.Activations);
        if (!runtime) return;
        writer.Int32(row.Target); writer.Int32(row.Task); writer.Int32(row.Active ? 1 : 0);
        writer.Int32(row.LockTarget); writer.Int64(row.LockDueUs);
        writer.Int64(row.MotionEpoch);
    }
}

public sealed class DroneApi(ITableView<DroneRow> rows)
{
    public DroneRow Read(EntityId drone) => rows.Read(drone);
    public bool InSpace(EntityId drone) => rows.Read(drone).Status is DroneStatus.Deployed or DroneStatus.Returning;
}
