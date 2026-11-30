using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Station;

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
    public double Distance(EntityId a, EntityId b) => (Read(b).Position - Read(a).Position).Length();
}

/// <summary>
/// Owns motion anchors. Live combat samples between commits; fit-backed ships commit every second.
/// Non-live fixtures retain tick-sampled reads; stationary legacy ships schedule no motion work.
/// </summary>
public sealed class SpaceFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Space);
    public ISimulationModule Create() => new SpaceModule(definition);
}

internal sealed partial class SpaceModule(CombatDefinition definition) : ISimulationModule
{
    private const long TickUs = 1_000_000;
    private TableWriter<SpaceRow> rows = null!;
    private TableWriter<MotionRow> controls = null!;
    private FittedApi fitted = null!;
    private FittedCommands attributes = null!;
    private StationApi? station;
    private StationCommands? stationCommands;
    private DefenseCommands? pulseDamage;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new SpaceCodec());
        var moving = definition.LiveControls;
        for (var i = 0; i < definition.BodyCount; i++)
        {
            var body = definition.Body(i);
            rows.Write(definition.BodyEntity(i), new SpaceRow(body.Position, body.Velocity));
            if (definition.IsShip(definition.BodyEntity(i)) && body.Motion is not null) moving = true;
        }
        context.Publish(new SpaceApi(definition.LiveControls ? new SampledView(this, context) : rows.View));
        if (!moving) return;
        controls = context.CreateTable(new MotionCodec());
        for (var i = 0; i < definition.Ships.Length; i++)
        {
            var motion = definition.Ships[i].Motion;
            if (motion is null && !definition.LiveControls) continue;
            var ship = definition.Ship(i);
            controls.Write(ship, new(motion?.Thrust ?? Vec3.Zero, 0));
        }
        ScheduleTick(context, TickUs);
        if (definition.LiveControls)
        { InitializeNavigation(context); InitializeWarp(context); InitializeMicroJumps(context);
            InitializeSmartbombs(context); }
    }

    public void Bind(ModuleContext context)
    {
        if (definition.PulseHitCapacity > 0) pulseDamage = DefenseCommands.Bind(context);
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        attributes = FittedCommands.Bind(context, definition);
        if (definition.LiveControls)
        {
            capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
            warpPayment = CapacitorCommands.Bind(context);
              if (microJumps is not null || smartbombs is not null)
                  thermal = context.Api<ThermalApi>(EveModules.Id(EveModule.Fitted));
            if (scramblers.Length > 0) tackle = context.Api<Warp.WarpApi>(EveModules.Id(EveModule.Warp));
        }
        if (definition.StationLifecycle)
        {
            station = context.Api<StationApi>(StationFactory.Module);
            stationCommands = new(context);
        }
    }
    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        if (definition.LiveControls && item.Data.Code == 7) { Guide(item, context); return; }
        if (definition.LiveControls && item.Data.Code == 8) { RequestWarp(item, context); return; }
        if (definition.LiveControls && item.Data.Code == 9) { PrepareWarp(item, context); return; }
        if (definition.LiveControls && item.Data.Code == 10) { ArriveWarp(item, context); return; }
        if (definition.LiveControls && item.Data.Code == DelayedDisplacement.StartCode)
        { StartDisplacement(item, context); return; }
        if (definition.LiveControls && item.Data.Code == DelayedDisplacement.CompleteCode)
        { CompleteDisplacement(item, context); return; }
        if (definition.LiveControls && RadialPulse.IsPulseCode(item.Data.Code))
        { EmitPulse(item, context); return; }
        if (definition.LiveControls && item.Data.Code == DelayedRadialPulse.StartCode)
        { StartDelayedPulse(item, context); return; }
        if (definition.LiveControls && item.Data.Code == DelayedRadialPulse.DueCode)
        { ResolveDelayedPulse(item, context); return; }
        if (definition.LiveControls && item.Data.Code is >= 2 and <= 6)
        { Navigate(item, context); return; }
        if (item.Data.Code == PaySmartbomb || (item.Data.Code is ReplayControls.Start or ReplayControls.Stop
            && definition.ModuleOf(item.Data.Entity).Kind == ModuleKind.Smartbomb))
        { HandleSmartbomb(item, context); return; }
        if (item.Data.Code is ReplayControls.Start or ReplayControls.Stop or PayMicroJump or CompleteMicroJump)
        { HandleMicroJump(item, context); return; }
        AdvanceShips(context);
        if (definition.LiveControls) UpdateNavigation(context);
        ScheduleTick(context, checked(context.TimeUs + TickUs));
    }

    private void AdvanceShips(ModuleContext context)
    {
        for (var i = 0; i < definition.Ships.Length; i++)
            if ((definition.LiveControls || definition.Ships[i].Motion is not null)
                && context.IsAlive(definition.Ship(i))
                && (station is null || station.InSpace(definition.Ship(i))))
                Advance(definition.Ship(i), context.TimeUs);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var data = command.Data;
        if (data.Code == ReplayControls.Death)
        {
            if (definition.ModuleOf(data.Subject).Kind == ModuleKind.Smartbomb)
            { smartbombs!.Write(data.Subject, default); return; }
            var row = microJumps.Read(data.Subject);
            if (row.Spooling) EndMicroJump(data.Subject, fitted.Resolve(data.Subject), row, context);
            return;
        }
        if (data.Code == Destruction.Command)
        {
            if (warps.Read(data.Target).Stage is WarpStage.Preparing or WarpStage.InTransit)
            {
                Advance(data.Target, context.TimeUs);
                CancelWarp(data.Target, context);
                navigation.Write(data.Target, new(NavigationMode.Stop, EntityId.None, 0));
                controls.Write(data.Target, new(Vec3.Zero, context.TimeUs));
            }
            return;
        }
        if ((SpaceCommand)data.Code == SpaceCommand.Dock)
        {
            Advance(data.Target, context.TimeUs);
            if (definition.LiveControls && warps.Read(data.Target).Stage == WarpStage.Preparing)
            {
                CancelWarp(data.Target, context);
                navigation.Write(data.Target, new(NavigationMode.Stop, EntityId.None, 0));
            }
            rows.Write(data.Target, rows.Read(data.Target) with { Velocity = Vec3.Zero });
            controls.Write(data.Target, new(Vec3.Zero, context.TimeUs));
            return;
        }
        if ((SpaceCommand)data.Code is SpaceCommand.Position or SpaceCommand.Velocity)
        {
            var row = rows.Read(data.Target);
            var vector = new Vec3(data.A, data.B, data.C);
            rows.Write(data.Target, (SpaceCommand)data.Code == SpaceCommand.Position
                ? row with { Position = vector } : row with { Velocity = vector });
            return;
        }
        Advance(data.Target, context.TimeUs);
        // An effect boundary commits old-parameter motion, but does not change steering or protection.
        if ((SpaceCommand)data.Code == SpaceCommand.Anchor) return;
        switch ((SpaceCommand)data.Code)
        {
            case SpaceCommand.Thrust:
                SetMovementThrust(data.Target, new(data.A, data.B, data.C), context.TimeUs);
                break;
            case SpaceCommand.BaseAttribute:
                attributes.SetBase(data.Target, checked((int)data.Token), data.Value);
                break;
            default: throw new KernelFaultException(KernelFault.Registration);
        }
    }

    public void Settle(ModuleContext context) { }

    /// <summary>
    /// Direct controls and persistent navigation share the station owner's movement notification.
    /// Only nonzero translational thrust or steering an already moving ship ends protection.
    /// Align steering changes heading without accelerating a stationary ship.
    /// </summary>
    private void SetMovementThrust(EntityId ship, Vec3 thrust, long nowUs, bool steeringOnly = false)
    {
        controls.Write(ship, new(thrust, nowUs));
        if (steeringOnly ? rows.Read(ship).Velocity != Vec3.Zero : thrust != Vec3.Zero)
            stationCommands?.EndProtection(ship);
    }

    private void Advance(EntityId ship, long nowUs)
    {
        var control = controls.Read(ship);
        if (control.AnchorUs == nowUs) return;
        var sample = Integrate(ship, rows.Read(ship), control, nowUs);
        rows.Write(ship, sample.Body);
        if (definition.LiveControls && navigation.Read(ship) is { Mode: NavigationMode.Align } nav)
            navigation.Write(ship, nav with { Heading = sample.Heading });
        controls.Write(ship, control with { AnchorUs = nowUs });
    }

    private static void ScheduleTick(ModuleContext context, long timeUs) =>
        context.Schedule(new(timeUs, EvePhases.Id(EvePhase.PreDecisionRepair), long.MinValue,
            context.Id, 1, EntityId.None, 0, 0));
}
