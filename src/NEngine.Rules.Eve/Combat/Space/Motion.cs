using NEngine.Kernel.Attributes;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>Admitted motion intent; capability slots and program belong to the fitted owner.</summary>
public sealed record MotionDefinition(Vec3 Thrust);

/// <summary>Motion control and integration anchor, registered beside the kinematic table.</summary>
public readonly record struct MotionRow(Vec3 Thrust, long AnchorUs);

internal sealed class MotionCodec : IRowCodec<MotionRow>
{
    public void Write(StateWriter writer, in MotionRow row)
    {
        writer.Double(row.Thrust.X); writer.Double(row.Thrust.Y); writer.Double(row.Thrust.Z);
        writer.Int64(row.AnchorUs);
    }
}

/// <summary>Published EVE exponential acceleration, generalized to a constant velocity vector.
/// https://wiki.eveuniversity.org/index.php?title=Acceleration&amp;oldid=223978
/// tau = inertia * mass / 1e6; dv/dt = (desired - v)/tau. Position is the exact integral of velocity.
/// Parameters and intent stay constant between anchors; ticks and parameter changes end each interval.</summary>
internal static class Motion
{
    public static SpaceRow Advance(in SpaceRow row, Vec3 thrust, double speed, double inertia, double mass,
        double seconds)
    {
        var tau = inertia * mass / 1_000_000;
        if (!double.IsFinite(tau) || tau <= 0 || !double.IsFinite(speed) || speed < 0)
            throw new ArithmeticException("Invalid settled motion parameters.");
        var desired = thrust * speed;
        var delta = row.Velocity - desired;
        var fraction = 1 - DetMath.Exp(-seconds / tau);
        var velocity = row.Velocity - delta * fraction;
        var position = row.Position + desired * seconds + delta * (tau * fraction);
        if (!Finite(position) || !Finite(velocity)) throw new ArithmeticException("Non-finite motion state.");
        return new(position, velocity);
    }

    private static bool Finite(Vec3 v) => double.IsFinite(v.X) && double.IsFinite(v.Y) && double.IsFinite(v.Z);
}

internal enum SpaceCommand { Thrust = 1, BaseAttribute, Position, Velocity, Dock, Anchor }

/// <summary>Commands from trusted rules consuming admitted ships, slots and finite control values.
/// Attribute updates sample a base slot, leaving all fitting bonuses to the compiled program.
/// Thrust is a direction times throttle in [0,1]; zero requests braking.</summary>
public sealed class SpaceCommands
{
    private readonly ModuleContext producer;
    private SpaceCommands(ModuleContext producer) => this.producer = producer;

    public static SpaceCommands Bind(ModuleContext producer)
    {
        _ = producer.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        return new(producer);
    }

    internal static SpaceCommands BindKinematics(ModuleContext producer)
    {
        _ = producer.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        return new(producer);
    }

    internal void SetKinematics(EntityId entity, in SpaceRow row)
    {
        producer.Send(EveModules.Id(EveModule.Space), new(entity, entity, EntityId.None,
            (int)SpaceCommand.Position, 0, 0, row.Position.X, row.Position.Y, row.Position.Z));
        producer.Send(EveModules.Id(EveModule.Space), new(entity, entity, EntityId.None,
            (int)SpaceCommand.Velocity, 0, 0, row.Velocity.X, row.Velocity.Y, row.Velocity.Z));
    }

    internal void Dock(EntityId ship) =>
        producer.Send(EveModules.Id(EveModule.Space), new(ship, ship, EntityId.None, (int)SpaceCommand.Dock, 0, 0));

    /// <summary>
    /// End a live motion interval before a fitted mutation settles. Keep the mutation's source identity
    /// so SourceThenProducer command ordering cannot move the attribute mutation ahead of this command.
    /// This commits only the affected ship, using the still-published old fitted parameters; no control
    /// or navigation intent changes and no station movement notification is emitted.
    /// </summary>
    internal static void AnchorBeforeChange(ModuleContext producer, EntityId source, EntityId ship) =>
        producer.Send(EveModules.Id(EveModule.Space),
            new(source, ship, EntityId.None, (int)SpaceCommand.Anchor, 0, 0));

    public void SetThrust(EntityId ship, Vec3 thrust) =>
        producer.Send(EveModules.Id(EveModule.Space),
            new(ship, ship, EntityId.None, (int)SpaceCommand.Thrust, 0, 0, thrust.X, thrust.Y, thrust.Z));

    public void SetBase(EntityId ship, int slot, double value) =>
        producer.Send(EveModules.Id(EveModule.Space),
            new(ship, ship, EntityId.None, (int)SpaceCommand.BaseAttribute, slot, value));
}
