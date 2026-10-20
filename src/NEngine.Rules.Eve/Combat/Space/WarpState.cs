using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Space;

public enum WarpStage : byte { None, Preparing, InTransit, Arrived, Failed }
public readonly record struct WarpRow(WarpStage Stage, Vec3 Endpoint, long DepartUs, long ArriveUs,
    double PaidGJ, TimerHandle Timer, long CommandSequence);

internal sealed class WarpCodec : IRowCodec<WarpRow>
{
    public void Write(StateWriter writer, in WarpRow row)
    {
        writer.Int32((int)row.Stage);
        writer.Double(row.Endpoint.X); writer.Double(row.Endpoint.Y); writer.Double(row.Endpoint.Z);
        writer.Int64(row.DepartUs); writer.Int64(row.ArriveUs); writer.Double(row.PaidGJ);
        writer.Int32(row.Timer.Slot); writer.Int64(row.Timer.Generation); writer.Int64(row.CommandSequence);
    }
}

/// <summary>Read-only travel state; the Space owner alone changes departure/arrival and motion.</summary>
public sealed class WarpTravelApi(ITableView<WarpRow> rows)
{
    public WarpRow Read(EntityId ship) => rows.Read(ship);
    public bool InTransit(EntityId ship) => Read(ship).Stage == WarpStage.InTransit;
}
