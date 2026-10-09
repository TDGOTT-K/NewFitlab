using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>Kinematic state of one ship. Written only by this module.</summary>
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
/// Owns positions and velocities. Fit-backed ships advance every second before combat work at that tick.
/// Legacy stationary ships retain their original state and schedule no motion work.
/// </summary>
public sealed class SpaceFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Space);
    public ISimulationModule Create() => new SpaceModule(definition);
}

internal sealed class SpaceModule(CombatDefinition definition) : ISimulationModule
{
    private const long TickUs = 1_000_000;
    private TableWriter<SpaceRow> rows = null!;
    private TableWriter<MotionRow> controls = null!;
    private AttributeTableWriter attributes = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new SpaceCodec());
        var moving = false;
        for (var i = 0; i < definition.BodyCount; i++)
        {
            var body = definition.Body(i);
            rows.Write(definition.BodyEntity(i), new SpaceRow(body.Position, body.Velocity));
            if (definition.IsShip(definition.BodyEntity(i)) && body.Motion is not null) moving = true;
        }
        context.Publish(new SpaceApi(rows.View));
        if (!moving) return;
        controls = context.CreateTable(new MotionCodec());
        attributes = context.CreateAttributeTable();
        for (var i = 0; i < definition.Ships.Length; i++)
        {
            var motion = definition.Ships[i].Motion;
            if (motion is null) continue;
            var ship = definition.Ship(i);
            controls.Write(ship, new(motion.Thrust, 0));
            attributes.Attach(ship, motion.Program);
        }
        context.Publish(new MotionApi(context.ReadAttributes(context.Id, 2)));
        ScheduleTick(context, TickUs);
    }

    public void Bind(ModuleContext context) { }
    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        for (var i = 0; i < definition.Ships.Length; i++)
            if (definition.Ships[i].Motion is not null && context.IsAlive(definition.Ship(i)))
                Advance(definition.Ship(i), context.TimeUs);
        ScheduleTick(context, checked(context.TimeUs + TickUs));
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var data = command.Data;
        if ((SpaceCommand)data.Code is SpaceCommand.Position or SpaceCommand.Velocity)
        {
            var row = rows.Read(data.Target);
            var vector = new Vec3(data.A, data.B, data.C);
            rows.Write(data.Target, (SpaceCommand)data.Code == SpaceCommand.Position
                ? row with { Position = vector } : row with { Velocity = vector });
            return;
        }
        Advance(data.Target, context.TimeUs);
        switch ((SpaceCommand)data.Code)
        {
            case SpaceCommand.Thrust:
                controls.Write(data.Target, new(new(data.A, data.B, data.C), context.TimeUs));
                break;
            case SpaceCommand.BaseAttribute:
                attributes.SetBase(data.Target, checked((int)data.Token), data.Value);
                break;
            default: throw new KernelFaultException(KernelFault.Registration);
        }
    }

    public void Settle(ModuleContext context) { }

    private void Advance(EntityId ship, long nowUs)
    {
        var control = controls.Read(ship);
        if (control.AnchorUs == nowUs) return;
        var motion = definition.Body(ship.Index).Motion!;
        var row = rows.Read(ship);
        if (row.Velocity != Vec3.Zero || control.Thrust != Vec3.Zero)
            rows.Write(ship, Motion.Advance(row, control.Thrust, attributes.Get(ship, motion.SpeedSlot),
                attributes.Get(ship, motion.InertiaSlot), attributes.Get(ship, motion.MassSlot),
                (nowUs - control.AnchorUs) / 1_000_000.0));
        controls.Write(ship, control with { AnchorUs = nowUs });
    }

    private static void ScheduleTick(ModuleContext context, long timeUs) =>
        context.Schedule(new(timeUs, EvePhases.Id(EvePhase.PreDecisionRepair), long.MinValue,
            context.Id, 1, EntityId.None, 0, 0));
}
