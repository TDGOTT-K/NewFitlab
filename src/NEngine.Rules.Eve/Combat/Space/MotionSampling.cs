using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Space;

internal sealed partial class SpaceModule
{
    /// <summary>
    /// Combat reads sample the current instant without committing an integration interval.
    /// Only the server tick and this ship's own controls/guidance move its anchor. In particular,
    /// reading an aligning target must not split its midpoint integration or normalize its heading again.
    /// The clock and all anchors remain kernel-owned/restorable; this view has no mutable sampling cache.
    /// </summary>
    private sealed class SampledView(SpaceModule owner, ModuleContext clock) : ITableView<SpaceRow>
    {
        public SpaceRow Read(EntityId entity) => owner.Sample(entity, clock.TimeUs);
    }

    private SpaceRow Sample(EntityId entity, long nowUs)
    {
        var row = rows.Read(entity);
        // Independent bodies retain their own movement owner; docked ships keep their stored pose.
        if (!definition.IsShip(entity)
            || !definition.LiveControls && definition.Ships[definition.ShipOrdinal(entity)].Motion is null
            || station is not null && !station.InSpace(entity)) return row;
        var control = controls.Read(entity);
        if (control.AnchorUs == nowUs) return row;
        return Integrate(entity, row, control, nowUs).Body;
    }

    /// <summary>Pure projection shared by current-time reads and owner-only anchor commits.</summary>
    private (SpaceRow Body, Vec3 Heading) Integrate(EntityId ship, SpaceRow row, MotionRow control, long nowUs)
    {
        var seconds = (nowUs - control.AnchorUs) / 1_000_000.0;
        if (definition.LiveControls && navigation.Read(ship) is { Mode: NavigationMode.Align } nav)
        {
            var response = fitted.Inertia(ship) * fitted.Mass(ship) / 1_000_000;
            var heading = AlignSteering.Turn(nav.Heading, control.Thrust, seconds / response);
            var middle = AlignSteering.Turn(nav.Heading, control.Thrust, seconds / response / 2);
            var speed = row.Velocity.Length();
            return (new(row.Position + middle * (speed * seconds), heading * speed), heading);
        }
        if (row.Velocity == Vec3.Zero && control.Thrust == Vec3.Zero) return (row, default);
        return (Motion.Advance(row, control.Thrust, fitted.MaxSpeed(ship),
            fitted.Inertia(ship), fitted.Mass(ship), seconds), default);
    }
}
