using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Injection;

/// <summary>Finite installed charge stock, paid cycle and last injection are all replayable owned state.</summary>
public readonly record struct InjectionRow(bool Active, long ReadyAtUs, long Activations, int Ammo, int Reserve,
    long Consumed, long PendingCause, long ResolvedAtUs, double Requested, double Applied,
    double Before, double After);

internal sealed class InjectionCodec : IRowCodec<InjectionRow>
{
    public void Write(StateWriter writer, in InjectionRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.Activations);
        writer.Int32(row.Ammo);
        writer.Int32(row.Reserve);
        writer.Int64(row.Consumed);
        writer.Int64(row.PendingCause);
        writer.Int64(row.ResolvedAtUs);
        writer.Double(row.Requested);
        writer.Double(row.Applied);
        writer.Double(row.Before);
        writer.Double(row.After);
    }
}

public sealed class InjectionApi(ITableView<InjectionRow> rows)
{
    public InjectionRow Read(EntityId module) => rows.Read(module);
}

public sealed class InjectionFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Injection);
    public ISimulationModule Create() => new InjectionModule(definition);
}

internal sealed class InjectionModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<InjectionRow> rows = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private FittedApi fitted = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new InjectionCodec());
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            ref readonly var module = ref definition.Modules[i];
            if (module.Kind != ModuleKind.Injection) continue;
            var entity = definition.Module(i);
            rows.Write(entity, new(module.Active, 0, 0, module.Ammo, module.ReloadReserve, 0, -1, -1, 0, 0, 0, 0));
            if (module.Active) context.Schedule(ModuleCycle.Activation(context.Id, entity, 0, 1));
        }
        context.Publish(new InjectionApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        payments = CapacitorCommands.Bind(context);
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var control = rows.Read(item.Data.Entity);
        if (ReplayControls.Command(definition, context, item,
            control.Active, control.ReadyAtUs, out var active))
        {
            rows.Write(item.Data.Entity, control with { Active = active,
                PendingCause = item.Data.Code == ReplayControls.Death ? -1 : control.PendingCause });
            return;
        }
        if (item.Data.Code == 1) Activate(item.Data.Entity, context);
        else Resolve(item.Data.Entity, context);
    }

    private void Activate(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        if (definition.ReplayProjection && (!row.Active
            || context.TimeUs < row.ReadyAtUs)) return;
        var ship = definition.Ship(module.Ship);
        if (row.Ammo == 0)
        {
            rows.Write(entity, row with { Active = false });
            context.Emit((int)EveEvent.ActivationFailed, ship, ship, entity, 0, reason: (int)EveReason.NoAmmo);
            return;
        }
        // Effect 48 has no discharge attribute: the admitted payment is zero even at empty capacitor.
        var activation = context.Emit((int)EveEvent.Activated, ship, ship, entity, module.CapacitorCost);
        var ready = checked(context.TimeUs + module.CycleUs);
        rows.Write(entity, row with
        {
            Activations = row.Activations + 1, Ammo = row.Ammo - 1, Consumed = row.Consumed + 1,
            ReadyAtUs = ready, PendingCause = activation,
        });
        context.Emit((int)EveEvent.AmmunitionConsumed, ship, EntityId.None, entity, 1, activation);
        context.Schedule(new(context.TimeUs, EvePhases.Id(EvePhase.ActivationRepair), entity.Index,
            context.Id, 2, entity, 0, 0));
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, 1));
    }

    private void Resolve(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        var ship = definition.Ship(module.Ship);
        var before = capacitor.Amount(ship, context.TimeUs);
        if (definition.ReplayProjection && row.PendingCause < 0) return;
        var requested = module.Injection!.Amount;
        var applied = Math.Min(requested, capacitor.Capacity(ship) - before);
        payments.Gain(ship, entity, applied);
        rows.Write(entity, row with
        {
            PendingCause = -1, ResolvedAtUs = context.TimeUs, Requested = requested, Applied = applied,
            Before = before, After = before + applied,
        });
        var resolved = context.Emit((int)EveEvent.EnergyResolved, ship, ship, entity, applied, row.PendingCause,
            (int)(applied == 0 ? EveReason.RecipientFull : EveReason.None));
        ProjectionFacts.Beam(context, definition, resolved, ship, ship, entity);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }
    public void Settle(ModuleContext context) { }
}
