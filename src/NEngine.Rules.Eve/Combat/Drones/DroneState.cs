using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Drones;

// Task: 0 idle, 1 engage, 2 ended, 3 return-and-orbit (active native ReturnDrone, still deployed).
// AnchorUs is the last guidance/command sample; runtime Motion retains the last changed motion interval.
public readonly record struct DroneRow(DroneStatus Status, Vec3 DesiredVelocity, long AnchorUs,
    long ReadyAtUs, long Activations, int Target = -1, int Task = 0, bool Active = false,
    int LockTarget = -1, long LockDueUs = 0, long MotionEpoch = 0, DroneMotionAnchor Motion = default);

public readonly record struct DroneMotionAnchor(long TimeUs, Vec3 Position, Vec3 Velocity, Vec3 DesiredVelocity);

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
        writer.Int64(row.Motion.TimeUs);
        writer.Double(row.Motion.Position.X); writer.Double(row.Motion.Position.Y);
        writer.Double(row.Motion.Position.Z);
        writer.Double(row.Motion.Velocity.X); writer.Double(row.Motion.Velocity.Y);
        writer.Double(row.Motion.Velocity.Z);
        writer.Double(row.Motion.DesiredVelocity.X); writer.Double(row.Motion.DesiredVelocity.Y);
        writer.Double(row.Motion.DesiredVelocity.Z);
    }
}

public sealed class DroneApi(ITableView<DroneRow> rows)
{
    public DroneRow Read(EntityId drone) => rows.Read(drone);
<<<<<<< HEAD
    public bool InSpace(EntityId drone) =>
        rows.Read(drone).Status is DroneStatus.Deployed or DroneStatus.Returning or DroneStatus.Abandoned;
=======
    public bool InSpace(EntityId drone) => rows.Read(drone).Status is
        DroneStatus.Deployed or DroneStatus.Returning or DroneStatus.Abandoned;
    public bool OccupiesResources(EntityId drone) => rows.Read(drone).Status is
        DroneStatus.Deployed or DroneStatus.Returning;
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
}
