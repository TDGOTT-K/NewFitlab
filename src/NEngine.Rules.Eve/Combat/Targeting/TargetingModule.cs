using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Ecm;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Targeting;

/// <summary>
/// Historical scalar-slice lock layout (-1 empty); live sessions use fitted-capacity LockSlot tables.
/// C5 removes locks on hull destruction; C7 removes out-of-range locks after fitted sensor settlement.
/// </summary>
public readonly record struct LockRow(int T0, int T1, int T2, int T3)
{
    public const int Slots = 4;
    public static LockRow Empty => new(-1, -1, -1, -1);

    public bool Contains(int target) => T0 == target || T1 == target || T2 == target || T3 == target;
    public LockRow Without(int target) => new(T0 == target ? -1 : T0, T1 == target ? -1 : T1,
        T2 == target ? -1 : T2, T3 == target ? -1 : T3);
    internal LockRow With(int target) => T0 == -1 ? this with { T0 = target }
        : T1 == -1 ? this with { T1 = target } : T2 == -1 ? this with { T2 = target } : this with { T3 = target };

    public static LockRow From(ReadOnlySpan<int> targets) =>
        new(At(targets, 0), At(targets, 1), At(targets, 2), At(targets, 3));
    private static int At(ReadOnlySpan<int> targets, int i) => i < targets.Length ? targets[i] : -1;
}

internal sealed class LockCodec : IRowCodec<LockRow>
{
    public void Write(StateWriter writer, in LockRow row)
    {
        writer.Int32(row.T0);
        writer.Int32(row.T1);
        writer.Int32(row.T2);
        writer.Int32(row.T3);
    }
}

public sealed class TargetingApi
{
    private readonly CombatDefinition definition;
    private readonly ITableView<LockRow> rows;
    internal ITableView<LockSlot>[]? Slots { get; set; }
    public int AcquisitionSlots => Slots?.Length ?? 1;
    private DefenseApi defense = null!;
    private SpaceApi space = null!;
    private EcmApi? ecm;
    private FittedApi fitted = null!;
    internal StationApi? Station { get; set; }
    internal ITableView<AcquisitionTimer>? Acquisitions { get; set; }
    public AcquisitionTimer Pending(EntityId ship) => Pending(ship, 0);
    public AcquisitionTimer Pending(EntityId ship, int slot)
    {
        if (Slots is not null)
        {
            var row = Slots[slot].Read(ship);
            return row.Target >= 0 && !row.Locked ? row.Pending : new(default, EntityId.None);
        }
        return Acquisitions is null ? new(default, EntityId.None) : Acquisitions.Read(ship);
    }

    internal TargetingApi(CombatDefinition definition, ITableView<LockRow> rows)
    {
        this.definition = definition;
        this.rows = rows;
    }

    internal void Bind(DefenseApi defenseApi, SpaceApi spaceApi, EcmApi? ecmApi, FittedApi fittedApi)
    {
        defense = defenseApi;
        space = spaceApi;
        ecm = ecmApi;
        fitted = fittedApi;
    }

    public bool Contains(EntityId ship, EntityId target)
    {
        if (Slots is null) return rows.Read(ship).Contains(target.Index);
        for (var i = 0; i < Slots.Length; i++)
            if (Slots[i].Read(ship) is { Locked: true } row && row.Target == target.Index) return true;
        return false;
    }

    /// <summary>
    /// Read completed hull-lock membership into one caller-owned entry per admitted ship ordinal.
    /// Non-hull targets are omitted and duplicate slots collapse, as with per-hull Contains queries.
    /// </summary>
    public void ReadLockedShips(EntityId ship, Span<bool> lockedShips)
    {
        lockedShips.Clear();
        if (Slots is null)
        {
            var row = rows.Read(ship);
            MarkLockedShip(row.T0, lockedShips);
            MarkLockedShip(row.T1, lockedShips);
            MarkLockedShip(row.T2, lockedShips);
            MarkLockedShip(row.T3, lockedShips);
        }
        else
            for (var i = 0; i < Slots.Length; i++)
                if (Slots[i].Read(ship) is { Locked: true } row)
                    MarkLockedShip(row.Target, lockedShips);
    }

    private void MarkLockedShip(int target, Span<bool> lockedShips)
    {
        var entity = new EntityId(target, 0);
        if (definition.IsShip(entity)) lockedShips[definition.ShipOrdinal(entity)] = true;
    }

    /// <summary>Completed and pending targets reserve fitted slots; old capture slices retain their layout.</summary>
    public EveReason AcquisitionFailure(EntityId ship, EntityId target)
    {
        if (Slots is not null)
        {
            var used = 0;
            for (var i = 0; i < Slots.Length; i++)
            {
                var slot = Slots[i].Read(ship);
                if (slot.Target == target.Index) return EveReason.None;
                if (slot.Target >= 0) used++;
            }
            return used >= Maximum(ship) ? EveReason.LockLimit : EveReason.None;
        }
        var row = rows.Read(ship);
        var pending = Pending(ship).Target;
        // Reserve one slot for the pending acquisition, so its completion cannot replace a completed lock.
        var count = LockCount(row) + (pending == EntityId.None ? 0 : 1);
        var limit = Math.Min(LockRow.Slots,
            definition.Body(ship.Index).Fitted?.MaxLockTargets ?? LockRow.Slots);
        if (!row.Contains(target.Index) && pending != target && count >= limit) return EveReason.LockLimit;
        return pending == EntityId.None || pending == target ? EveReason.None : EveReason.LockBusy;
    }

    public int Maximum(EntityId ship) => checked((int)(definition.Body(ship.Index).Fitted?.MaxLockTargets
        ?? definition.BodyCount - 1));

    private static int LockCount(LockRow row) => (row.T0 >= 0 ? 1 : 0) + (row.T1 >= 0 ? 1 : 0)
        + (row.T2 >= 0 ? 1 : 0) + (row.T3 >= 0 ? 1 : 0);

    /// <summary>
    /// Frozen <c>EffectSystem.LockFailure</c> then the TARGET_NOT_LOCKED check, in that order.
    /// C7 admits the captured ECM source exception and live dampened range; acquisition remains outside this slice.
    /// </summary>
    public EveReason Failure(EntityId ship, EntityId target, long nowUs = 0)
    {
        if (!defense.InSpace(target)) return EveReason.TargetDestroyed;
        if (!defense.InSpace(ship)) return EveReason.EntityNotInSpace;
        if (Station is not null && Station.Invulnerable(target, nowUs)) return EveReason.Immune;
        if (ecm is not null && !ecm.Allows(ship, target)) return EveReason.EcmSourceException;
        var range = fitted.LockRange(ship);
        if (space.Distance(ship, target) > range) return EveReason.OutOfRange;
        return Contains(ship, target) ? EveReason.None : EveReason.TargetNotLocked;
    }
}

public sealed class TargetingFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Targeting);
    public ISimulationModule Create() => new TargetingModule(definition);
}

internal sealed partial class TargetingModule(CombatDefinition definition) : ISimulationModule
{
    private TargetingApi api = null!;
    private TableWriter<LockRow> rows = null!;
    private FittedApi fitted = null!;
    private DefenseApi defense = null!;
    private SpaceApi space = null!;
    private StationCommands? stationCommands;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new LockCodec());
        for (var i = 0; i < definition.BodyCount; i++)
            rows.Write(definition.BodyEntity(i), LockRow.From(definition.Body(i).LockedTargets));
        if (definition.StationLifecycle || definition.LiveControls)
        {
            acquisitions = context.CreateTable(new AcquisitionCodec(definition.LiveControls));
            for (var i = 0; i < definition.Ships.Length; i++)
                acquisitions.Write(definition.Ship(i), new(default, EntityId.None));
        }
        api = new TargetingApi(definition, rows.View);
        var scalable = definition.LiveControls;
        for (var i = 0; i < definition.BodyCount; i++)
            scalable |= definition.Body(i).LockedTargets.Length > LockRow.Slots;
        if (scalable) InitializeSlots(context);
        if (definition.LiveControls) api.Acquisitions = acquisitions!.View;
        context.Publish(api);
    }

    public void Bind(ModuleContext context)
    {
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        api.Bind(context.Api<DefenseApi>(EveModules.Id(EveModule.Defense)),
            context.Api<SpaceApi>(EveModules.Id(EveModule.Space)),
            definition.Ships[0].EcmReceiver is null ? null : context.Api<EcmApi>(EveModules.Id(EveModule.Ecm)),
            context.Api<FittedApi>(EveModules.Id(EveModule.Fitted)));
        if (definition.StationLifecycle)
        {
            api.Station = context.Api<StationApi>(StationFactory.Module);
            stationCommands = new(context);
        }
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        if (slots is not null) { HandleSlots(item, context); return; }
        var ship = item.Data.Entity;
        var target = definition.Ship((int)item.Data.Token);
        if (definition.LiveControls && item.Data.Code == 3)
        {
            if (acquisitions!.Read(ship).Target == target) CancelAcquisition(ship, context);
            rows.Write(ship, rows.Read(ship).Without(target.Index));
            ProjectionFacts.Command(definition, context, item, ship, target, EntityId.None);
            return;
        }
        var allowed = defense.InSpace(ship) && defense.InSpace(target)
            && (api.Station is null || !api.Station.Invulnerable(target, context.TimeUs))
            && space.Distance(ship, target) <= fitted.LockRange(ship);
        var rejection = EveReason.None;
        if (definition.LiveControls)
        {
            var failure = api.Failure(ship, target, context.TimeUs);
            allowed &= failure is EveReason.None or EveReason.TargetNotLocked;
            // Preserve eligibility diagnostics before checking acquisition capacity or contention.
            rejection = allowed ? EveReason.None : failure;
            if (allowed && item.Data.Code == 1)
            {
                rejection = api.AcquisitionFailure(ship, target);
                allowed = rejection == EveReason.None;
            }
        }
        if (item.Data.Code == 2)
        {
            acquisitions!.Write(ship, new(default, EntityId.None));
            if (allowed)
            {
                rows.Write(ship, rows.Read(ship).With(target.Index));
                if (definition.LiveControls)
                    context.Emit((int)ProjectionFact.LockCompleted, ship, target, EntityId.None, 0);
            }
            return;
        }
        ProjectionFacts.Command(definition, context, item, ship, target, EntityId.None, allowed, rejection);
        if (!allowed) return;
        stationCommands?.EndProtection(ship);
        if (definition.LiveControls && (rows.Read(ship).Contains(target.Index)
            || acquisitions!.Read(ship).Target == target)) return;
        var duration = checked((long)Math.Ceiling(fitted.LockDurationSeconds(ship, target) * 1_000_000));
        ScheduleAcquisition(ship, target, checked(context.TimeUs + duration), item.Data.Token, context);
        if (definition.LiveControls)
            context.Emit((int)ProjectionFact.LockStarted, ship, target, EntityId.None, duration);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (slots is not null) { ApplySlots(command, context); return; }
        if (command.Data.Code == 2)
        {
            var ship = command.Data.Source;
            var target = command.Data.Target;
            rows.Write(ship, rows.Read(ship).Without(target.Index));
            context.Emit((int)EveEvent.LockLost, ship, target, EntityId.None, 0,
                reason: (int)EveReason.OutOfRange);
            return;
        }
        var destroyed = command.Data.Target;
        var reason = command.Data.Token == (long)EveReason.TargetUnavailable
            ? EveReason.TargetUnavailable : EveReason.TargetDestroyed;
        for (var i = 0; i < definition.Ships.Length; i++)
        {
            var ship = definition.Ship(i);
            var row = rows.Read(ship);
            if (acquisitions is not null && (ship == destroyed || acquisitions.Read(ship).Target == destroyed))
                CancelAcquisition(ship, context);
            if (ship == destroyed)
            {
                for (var t = 0; t < definition.Ships.Length; t++)
                    if (row.Contains(definition.Ship(t).Index))
                        context.Emit((int)EveEvent.LockLost, ship, definition.Ship(t), EntityId.None, 0,
                            reason: (int)EveReason.SourceUnavailable);
                rows.Write(ship, LockRow.Empty);
            }
            else if (row.Contains(destroyed.Index))
            {
                rows.Write(ship, row.Without(destroyed.Index));
                context.Emit((int)EveEvent.LockLost, ship, destroyed, EntityId.None, 0,
                    reason: (int)reason);
            }
        }
    }
    public void Settle(ModuleContext context) { }
}
