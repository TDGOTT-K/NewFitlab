using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Rules.Eve.Combat.Station;

public readonly record struct StationRow(bool Docked, long SessionUntilUs, long ProtectionUntilUs,
    long ServiceUntilUs, long Job, long CompletedJob, long Quantity, long Transferred,
    long Accepted, long Rejected, StationFailure Failure);

internal sealed class StationCodec : IRowCodec<StationRow>
{
    public void Write(StateWriter writer, in StationRow row)
    {
        writer.Int32(row.Docked ? 1 : 0);
        writer.Int64(row.SessionUntilUs); writer.Int64(row.ProtectionUntilUs);
        writer.Int64(row.ServiceUntilUs); writer.Int64(row.Job); writer.Int64(row.CompletedJob);
        writer.Int64(row.Quantity); writer.Int64(row.Transferred);
        writer.Int64(row.Accepted); writer.Int64(row.Rejected); writer.Int32((int)row.Failure);
    }
}

public sealed class StationApi(ITableView<StationRow> rows)
{
    public StationRow Read(EntityId ship) => rows.Read(ship);
    public bool InSpace(EntityId ship) => !Read(ship).Docked;
    public bool Invulnerable(EntityId ship, long nowUs) => nowUs < Read(ship).ProtectionUntilUs;
}

internal sealed class StationModule(CombatDefinition definition) : ISimulationModule
{
    private const long SessionUs = 10_000_000, ProtectionUs = 30_000_000;
    private TableWriter<StationRow> rows = null!;
    private SpaceCommands space = null!;
    private FittedApi fitted = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new StationCodec());
        for (var s = 0; s < definition.Ships.Length; s++)
            rows.Write(definition.Ship(s), new(false, 0, 0, -1, -1, -1,
                definition.Ships[s].Station!.InitialQuantity, 0, 0, 0, StationFailure.None));
        context.Publish(new StationApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        space = SpaceCommands.Bind(context);
        if (definition.ReplayProjection) fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var ship = item.Data.Entity;
        var row = rows.Read(ship);
        var parameters = definition.Ships[definition.ShipOrdinal(ship)].Station!;
        var kind = (StationEvent)item.Data.Code;
        if (kind == StationEvent.Complete)
        {
            rows.Write(ship, row with
            {
                Quantity = checked(row.Quantity + (long)item.Data.Value), Transferred = (long)item.Data.Value,
                ServiceUntilUs = -1, CompletedJob = row.Job, Job = -1,
            });
            context.Emit((int)EveEvent.StationResupplied, ship, ship, EntityId.None, item.Data.Value);
            return;
        }
        var failure = StationFailure.None;
        if (kind == StationEvent.Dock)
            failure = definition.LiveControls
                && context.Api<WarpTravelApi>(EveModules.Id(EveModule.Space)).InTransit(ship) ? StationFailure.InTransit
                : parameters.DockingPrevented ? StationFailure.DockingPrevented
                : context.TimeUs < row.SessionUntilUs ? StationFailure.SessionTimer
                : row.Docked ? StationFailure.AlreadyDocked : StationFailure.None;
        else if (kind == StationEvent.Undock)
            failure = !row.Docked ? StationFailure.NotDocked
                : context.TimeUs < row.SessionUntilUs ? StationFailure.SessionTimer
                : row.ServiceUntilUs >= 0 ? StationFailure.Busy : StationFailure.None;
        else if (kind == StationEvent.Resupply)
            failure = !row.Docked ? StationFailure.NotDocked
                : row.ServiceUntilUs >= 0 ? StationFailure.Busy
                : row.Quantity == parameters.Capacity || item.Data.Value == 0 ? StationFailure.Full
                : StationFailure.None;
        else if (row.Docked) failure = StationFailure.AlreadyDocked;
        if (failure != StationFailure.None)
        {
            rows.Write(ship, row with { Rejected = row.Rejected + 1, Failure = failure });
            ProjectionFacts.Command(definition, context, item, ship, ship, EntityId.None,
                accepted: false, reason: Reason(failure));
            return;
        }
        row = row with { Accepted = row.Accepted + 1, Failure = StationFailure.None };
        if (kind == StationEvent.Dock)
        {
            row = row with { Docked = true, SessionUntilUs = checked(context.TimeUs + SessionUs),
                ProtectionUntilUs = 0 };
            space.Dock(ship);
            context.Send(EveModules.Id(EveModule.Targeting), new(ship, ship, EntityId.None, 1, 0, 0));
            context.Send(EveModules.Id(EveModule.Turrets), new(ship, ship, EntityId.None, 1, 0, 0));
            CycleLifecycle.Notify(definition, fitted, context, ship);
        }
        else if (kind == StationEvent.Undock)
            row = row with { Docked = false, SessionUntilUs = checked(context.TimeUs + SessionUs),
                ProtectionUntilUs = checked(context.TimeUs + ProtectionUs) };
        else if (kind == StationEvent.Resupply)
        {
            var amount = Math.Min((long)item.Data.Value, parameters.Capacity - row.Quantity);
            row = row with { ServiceUntilUs = checked(context.TimeUs + parameters.ServiceDurationUs),
                Job = item.Data.Token };
            context.Schedule(new(row.ServiceUntilUs, EvePhases.Id(EvePhase.PreDecisionRepair), 0,
                context.Id, (int)StationEvent.Complete, ship, row.Job, amount));
        }
        else space.SetThrust(ship, new(item.Data.Value, 0, 0));
        rows.Write(ship, row);
        ProjectionFacts.Command(definition, context, item, ship, ship, EntityId.None);
        if (kind is StationEvent.Dock or StationEvent.Undock)
            context.Emit((int)(kind == StationEvent.Dock ? EveEvent.StationDocked : EveEvent.StationUndocked),
                ship, ship, EntityId.None, 0);
    }

    private static EveReason Reason(StationFailure failure) => failure switch
    {
        StationFailure.DockingPrevented => EveReason.UnsupportedMechanism,
        StationFailure.SessionTimer or StationFailure.Busy => EveReason.CycleInProgress,
        StationFailure.NotDocked => EveReason.SourceUnavailable,
        StationFailure.AlreadyDocked or StationFailure.InTransit => EveReason.EntityNotInSpace,
        StationFailure.Full => EveReason.RecipientFull,
        _ => EveReason.None,
    };

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var ship = command.Data.Target;
        var row = rows.Read(ship);
        if (row.ProtectionUntilUs > context.TimeUs)
            rows.Write(ship, row with { ProtectionUntilUs = 0 });
    }
    public void Settle(ModuleContext context) { }
}
