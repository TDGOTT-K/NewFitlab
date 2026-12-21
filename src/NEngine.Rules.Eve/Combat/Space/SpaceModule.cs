using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>Kinematic state of one ship. Written only by this module (motion migration extends it here).</summary>
public readonly record struct SpaceRow(Vec3 Position, Vec3 Velocity);

internal sealed class SpaceCodec : IRowCodec<SpaceRow>
{
    public void Write(StateWriter writer, in SpaceRow row)
    {
        writer.Double(row.Position.X);
        writer.Double(row.Position.Y);
        writer.Double(row.Position.Z);
        writer.Double(row.Velocity.X);
        writer.Double(row.Velocity.Y);
        writer.Double(row.Velocity.Z);
    }
}

public sealed class SpaceApi(ITableView<SpaceRow> rows)
{
    public SpaceRow Read(EntityId ship) => rows.Read(ship);
    public double Distance(EntityId a, EntityId b) => (rows.Read(b).Position - rows.Read(a).Position).Length();
}

/// <summary>
/// Owns positions and velocities. In this slice ships do not move: Admission rejects non-zero velocity until
/// the motion card (T201) adds the anchored exponential model here. Other modules only read positions.
/// </summary>
public sealed class SpaceFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Space);
    public ISimulationModule Create() => new SpaceModule(definition);
}

internal sealed class SpaceModule(CombatDefinition definition) : ISimulationModule
{
    public void Initialize(ModuleContext context)
    {
        var rows = context.CreateTable(new SpaceCodec());
        for (var i = 0; i < definition.ShipCount; i++)
        {
            var entity = definition.Ship(i);
            var ship = definition.ShipOf(entity);
            rows.Write(entity, new SpaceRow(ship.Position, ship.Velocity));
        }
        context.Publish(new SpaceApi(context.ReadTable<SpaceRow>(context.Id, 0)));
    }

    public void Bind(ModuleContext context) { }
    public void Handle(in ScheduledEvent item, ModuleContext context) { }
    public void Apply(in DeferredCommand command, ModuleContext context) { }
    public void Settle(ModuleContext context) { }
}
