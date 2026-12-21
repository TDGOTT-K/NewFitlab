using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>A projection from an owner's anchor, not a new integration boundary.</summary>
internal readonly record struct MotionSample(SpaceRow Kinematics, Vec3 Heading);

internal sealed partial class SpaceModule
{
    /// <summary>
    /// Combat and guidance read the same instant without moving either participant's anchor.
    /// In particular, observing align must not split its normalized midpoint integration interval.
    /// The clock belongs to the simulation, so restoring a snapshot also restores sampling time.
    /// </summary>
    internal SpaceRow Sample(EntityId entity)
    {
        var row = rows.Read(entity);
        // Drones have separate movement owners. Legacy stationary ships have no motion control row.
        if (!definition.IsShip(entity)
            || !definition.LiveControls && definition.Ships[definition.ShipOrdinal(entity)].Motion is null
            || station is not null && !station.InSpace(entity)) return row;
        return Integrate(entity, clock.TimeUs).Kinematics;
    }

    /// <summary>
    /// The single integration implementation used both for read-only sampling and owner commits.
    /// Only Advance commits the returned heading, kinematics and time. Guidance commits its own ship;
    /// the one-second movement clock retains the ordinary ships' integration boundaries.
    /// </summary>
    private MotionSample Integrate(EntityId ship, long nowUs)
    {
        var row = rows.Read(ship);
        var control = controls.Read(ship);
        var nav = definition.LiveControls ? navigation.Read(ship) : default;
        if (control.AnchorUs == nowUs) return new(row, nav.Heading);
        var seconds = (nowUs - control.AnchorUs) / 1_000_000.0;
        if (nav.Mode == NavigationMode.Align)
        {
            var response = fitted.Inertia(ship) * fitted.Mass(ship) / 1_000_000;
            var heading = AlignSteering.Turn(nav.Heading, control.Thrust, seconds / response);
            var middle = AlignSteering.Turn(nav.Heading, control.Thrust, seconds / response / 2);
            var speed = row.Velocity.Length();
            return new(new(row.Position + middle * (speed * seconds), heading * speed), heading);
        }
        if (row.Velocity == Vec3.Zero && control.Thrust == Vec3.Zero) return new(row, nav.Heading);
        return new(Motion.Advance(row, control.Thrust, fitted.MaxSpeed(ship),
            fitted.Inertia(ship), fitted.Mass(ship), seconds), nav.Heading);
    }
}
