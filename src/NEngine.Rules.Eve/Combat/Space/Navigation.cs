using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>A persistent maneuver intent, distinct from the motion owner's sampled thrust.</summary>
public readonly record struct NavigationRow(NavigationMode Mode, EntityId Target, double Range,
    TimerHandle Guidance = default, Vec3 Heading = default);
internal sealed class NavigationCodec : IRowCodec<NavigationRow>
{
    public void Write(StateWriter writer, in NavigationRow row)
    {
        if (row.Mode is NavigationMode.Stop or NavigationMode.Approach)
        {
            writer.Entity(row.Target);
            return;
        }
        writer.Int32((int)row.Mode);
        writer.Entity(row.Target);
        writer.Double(row.Range);
        if (row.Mode is NavigationMode.Orbit or NavigationMode.KeepAtRange)
        {
            writer.Int32(row.Guidance.Slot); writer.Int64(row.Guidance.Generation);
        }
        if (row.Mode == NavigationMode.Align)
        {
            writer.Double(row.Heading.X); writer.Double(row.Heading.Y); writer.Double(row.Heading.Z);
        }
    }
}
public sealed class NavigationApi(ITableView<NavigationRow> rows)
{
    public NavigationRow Read(EntityId ship) => rows.Read(ship);
}

public enum NavigationMode : byte { Stop, Approach, Orbit, KeepAtRange, Align, Warp }

internal enum NavigationCommand : byte { Approach = 2, Stop, Orbit, KeepAtRange, Align }

internal sealed partial class SpaceModule
{
    private TableWriter<NavigationRow> navigation = null!;
    private void InitializeNavigation(ModuleContext context)
    {
        navigation = context.CreateTable(new NavigationCodec());
        for (var i = 0; i < definition.Ships.Length; i++)
            navigation.Write(definition.Ship(i), new(NavigationMode.Stop, EntityId.None, 0));
        context.Publish(new NavigationApi(navigation.View));
    }

    private void Navigate(in ScheduledEvent item, ModuleContext context)
    {
        var ship = item.Data.Entity;
        var command = (NavigationCommand)item.Data.Code;
        var target = command == NavigationCommand.Stop ? EntityId.None : definition.Ship((int)item.Data.Token);
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var range = command is NavigationCommand.Orbit or NavigationCommand.KeepAtRange ? item.Data.Value : 0;
        var allowed = defense.InSpace(ship) && (target == EntityId.None || defense.InSpace(target))
            && (command is not (NavigationCommand.Orbit or NavigationCommand.KeepAtRange)
                || double.IsFinite(range) && range > 0);
        ProjectionFacts.Command(definition, context, item, ship, target, EntityId.None, allowed);
        if (!allowed) return;
        Advance(ship, context.TimeUs);
        context.CancelTimer(navigation.Read(ship).Guidance);
        CancelWarp(ship, context);
        var mode = command switch
        {
            NavigationCommand.Approach => NavigationMode.Approach,
            NavigationCommand.Orbit => NavigationMode.Orbit,
            NavigationCommand.KeepAtRange => NavigationMode.KeepAtRange,
            NavigationCommand.Align => NavigationMode.Align,
            _ => NavigationMode.Stop,
        };
        var heading = navigation.Read(ship).Mode == NavigationMode.Align
            ? navigation.Read(ship).Heading : AlignSteering.Unit(rows.Read(ship).Velocity, new(1, 0, 0));
        navigation.Write(ship, new(mode, target, range, Heading: heading));
        if (mode == NavigationMode.Stop) controls.Write(ship, new(Vec3.Zero, context.TimeUs));
        SetNavigationThrust(ship, context.TimeUs, defense);
        if (mode is NavigationMode.Orbit or NavigationMode.KeepAtRange)
            ScheduleGuidance(context, ship);
    }

    private void UpdateNavigation(ModuleContext context)
    {
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        for (var i = 0; i < definition.Ships.Length; i++)
            SetNavigationThrust(definition.Ship(i), context.TimeUs, defense);
    }

    private void SetNavigationThrust(EntityId ship, long now, DefenseApi defense)
    {
        var row = navigation.Read(ship);
        if (warps.Read(ship).Stage == WarpStage.InTransit) return;
        var target = row.Target;
        if (row.Mode == NavigationMode.Stop || target == EntityId.None) return;
        var thrust = Vec3.Zero;
        if (defense.InSpace(ship) && defense.InSpace(target))
        {
            if (row.Mode is NavigationMode.KeepAtRange or NavigationMode.Orbit)
                thrust = RelativeThrust(ship, Sample(target, now), row);
            else
            {
                var offset = Sample(target, now).Position - rows.Read(ship).Position;
                var distance = offset.Length();
                if (distance > 0) thrust = offset * (1 / distance);
            }
        }
        // Warp preparation owns its unavailable-target failure and must retain that target until then.
        else if (row.Mode != NavigationMode.Warp)
            navigation.Write(ship, new(NavigationMode.Stop, EntityId.None, 0));
        SetMovementThrust(ship, thrust, now, steeringOnly: row.Mode == NavigationMode.Align);
    }

    private Vec3 RelativeThrust(EntityId ship, SpaceRow target, NavigationRow row)
    {
        var speed = fitted.MaxSpeed(ship);
        var horizon = Math.Max(1, 2 * fitted.Inertia(ship) * fitted.Mass(ship) / 1_000_000);
        var offset = rows.Read(ship).Position - target.Position;
        var radial = GuidanceUnit(offset, new(1, 0, 0));
        var desired = target.Velocity - radial * ((offset.Length() - row.Range) / horizon);
        if (row.Mode == NavigationMode.Orbit)
        {
            var planar = new Vec3(offset.X, offset.Y, 0);
            var outward = GuidanceUnit(planar, new(0, 1, 0));
            desired = target.Velocity + Vec3.Cross(new(0, 0, 1), outward) * speed
                - outward * ((planar.Length() - row.Range) / horizon) - new Vec3(0, 0, offset.Z / horizon);
        }
        var length = desired.Length();
        return speed == 0 ? Vec3.Zero : desired * (1 / Math.Max(speed, length));
    }

    private static Vec3 GuidanceUnit(Vec3 vector, Vec3 fallback) =>
        vector.Length() < 1e-9 ? fallback : vector * (1 / vector.Length());

    private void ScheduleGuidance(ModuleContext context, EntityId ship)
    {
        var timer = context.ScheduleTimer(new((context.TimeUs / 100_000 + 1) * 100_000,
            EvePhases.Id(EvePhase.PreDecisionRepair), long.MinValue + 1, context.Id, 7, ship, 0, 0));
        navigation.Write(ship, navigation.Read(ship) with { Guidance = timer });
    }

    private void Guide(in ScheduledEvent item, ModuleContext context)
    {
        var row = navigation.Read(item.Data.Entity);
        if (row.Mode is not (NavigationMode.Orbit or NavigationMode.KeepAtRange)) return;
        // Commit only this maneuver's owner; target sampling must not move another ship's anchor.
        Advance(item.Data.Entity, context.TimeUs);
        SetNavigationThrust(item.Data.Entity, context.TimeUs,
            context.Api<DefenseApi>(EveModules.Id(EveModule.Defense)));
        if (navigation.Read(item.Data.Entity).Mode is NavigationMode.Orbit or NavigationMode.KeepAtRange)
            ScheduleGuidance(context, item.Data.Entity);
    }
}
