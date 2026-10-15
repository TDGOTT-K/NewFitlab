using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>A persistent maneuver intent, distinct from the motion owner's sampled thrust.</summary>
public readonly record struct NavigationRow(NavigationMode Mode, EntityId Target, double Range);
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
    }
}
public sealed class NavigationApi(ITableView<NavigationRow> rows)
{
    public NavigationRow Read(EntityId ship) => rows.Read(ship);
}

public enum NavigationMode : byte { Stop, Approach, Orbit, KeepAtRange, Align }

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
        var mode = command switch
        {
            NavigationCommand.Approach => NavigationMode.Approach,
            NavigationCommand.Orbit => NavigationMode.Orbit,
            NavigationCommand.KeepAtRange => NavigationMode.KeepAtRange,
            NavigationCommand.Align => NavigationMode.Align,
            _ => NavigationMode.Stop,
        };
        navigation.Write(ship, new(mode, target, range));
        if (mode == NavigationMode.Stop) controls.Write(ship, new(Vec3.Zero, context.TimeUs));
        SetNavigationThrust(ship, context.TimeUs, defense);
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
        var target = row.Target;
        if (row.Mode == NavigationMode.Stop || target == EntityId.None) return;
        var thrust = Vec3.Zero;
        if (defense.InSpace(ship) && defense.InSpace(target))
        {
            var offset = rows.Read(target).Position - rows.Read(ship).Position;
            var distance = offset.Length();
            if (distance > 0)
            {
                var radial = offset * (1 / distance);
                thrust = row.Mode switch
                {
                    NavigationMode.KeepAtRange => radial * Math.Sign(distance - row.Range),
                    NavigationMode.Orbit => OrbitThrust(radial, distance, row.Range),
                    _ => radial,
                };
            }
        }
        else navigation.Write(ship, new(NavigationMode.Stop, EntityId.None, 0));
        controls.Write(ship, new(thrust, now));
    }

    private static Vec3 OrbitThrust(Vec3 radial, double distance, double range)
    {
        var axis = Math.Abs(radial.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(0, 1, 0);
        var tangent = Vec3.Cross(radial, axis);
        var tangentLength = tangent.Length();
        if (tangentLength == 0) return radial;
        tangent *= 1 / tangentLength;
        var correction = Math.Clamp((distance - range) / Math.Max(range, 1), -1, 1);
        var desired = tangent + radial * correction;
        var length = desired.Length();
        return length == 0 ? Vec3.Zero : desired * (1 / length);
    }
}
