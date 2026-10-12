using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>A persistent target intent, distinct from the motion owner's sampled thrust.</summary>
public readonly record struct NavigationRow(EntityId Target);
internal sealed class NavigationCodec : IRowCodec<NavigationRow>
{
    public void Write(StateWriter writer, in NavigationRow row) => writer.Entity(row.Target);
}
public sealed class NavigationApi(ITableView<NavigationRow> rows)
{
    public NavigationRow Read(EntityId ship) => rows.Read(ship);
}

internal sealed partial class SpaceModule
{
    private TableWriter<NavigationRow> navigation = null!;
    private void InitializeNavigation(ModuleContext context)
    {
        navigation = context.CreateTable(new NavigationCodec());
        for (var i = 0; i < definition.Ships.Length; i++)
            navigation.Write(definition.Ship(i), new(EntityId.None));
        context.Publish(new NavigationApi(navigation.View));
    }

    private void Navigate(in ScheduledEvent item, ModuleContext context)
    {
        var ship = item.Data.Entity;
        var target = item.Data.Code == 3 ? EntityId.None : definition.Ship((int)item.Data.Token);
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var allowed = defense.InSpace(ship) && (target == EntityId.None || defense.InSpace(target));
        context.Emit((int)(allowed ? EveEvent.CommandAccepted : EveEvent.CommandRejected),
            ship, target, EntityId.None, 0);
        if (!allowed) return;
        Advance(ship, context.TimeUs);
        navigation.Write(ship, new(target));
        if (target == EntityId.None) controls.Write(ship, new(Vec3.Zero, context.TimeUs));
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
        var target = navigation.Read(ship).Target;
        if (target == EntityId.None) return;
        var thrust = Vec3.Zero;
        if (defense.InSpace(ship) && defense.InSpace(target))
        {
            var offset = rows.Read(target).Position - rows.Read(ship).Position;
            var distance = offset.Length();
            if (distance > 0) thrust = offset * (1 / distance);
        }
        else navigation.Write(ship, new(EntityId.None));
        controls.Write(ship, new(thrust, now));
    }
}
