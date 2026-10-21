using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Neutralizers;

/// <summary>Paid cycle and last delivered outcome, retained in snapshots without an event-history scan.</summary>
public readonly record struct NeutralizerRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long PendingCause, long ResolvedAtUs, double Requested, double Applied, double SourceAmount,
    double TargetBefore, double TargetAfter, double RangeMultiplier);

internal sealed class NeutralizerCodec : IRowCodec<NeutralizerRow>
{
    public void Write(StateWriter writer, in NeutralizerRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations);
        writer.Int64(row.PendingCause);
        writer.Int64(row.ResolvedAtUs);
        writer.Double(row.Requested);
        writer.Double(row.Applied);
        writer.Double(row.SourceAmount);
        writer.Double(row.TargetBefore);
        writer.Double(row.TargetAfter);
        writer.Double(row.RangeMultiplier);
    }
}

public sealed class NeutralizerApi(ITableView<NeutralizerRow> rows)
{
    public NeutralizerRow Read(EntityId module) => rows.Read(module);
}

public sealed class NeutralizerFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Neutralizers);
    public ISimulationModule Create() => new NeutralizerModule(definition);
}

internal enum NeutralizerEvent { Activate = 1, Resolve }

/// <summary>Fitted C6 neutralization. All payments precede energy delivery at the same boundary.</summary>
internal sealed class NeutralizerModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<NeutralizerRow> rows = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private SpaceApi space = null!;
    private TargetingApi targeting = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new NeutralizerCodec());
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            ref readonly var module = ref definition.Modules[i];
            if (module.Kind != ModuleKind.Neutralizer) continue;
            var entity = definition.Module(i);
            rows.Write(entity, new(module.Active, 0, -1, 0, -1, -1, 0, 0, 0, 0, 0, 0));
            if (module.Active && (module.HasTarget || module.Kind == ModuleKind.LocalRepair))
                context.Schedule(ModuleCycle.Activation(context.Id, entity, 0, (int)NeutralizerEvent.Activate));
        }
        context.Publish(new NeutralizerApi(rows.View));
    }

    private FittedApi fitted = null!;

    public void Bind(ModuleContext context)
    {
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        payments = CapacitorCommands.Bind(context);
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        targeting = context.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var control = rows.Read(item.Data.Entity);
        if (ReplayControls.Command(definition, context, item,
            control.Active, control.ReadyAtUs, out var active))
        {
            rows.Write(item.Data.Entity, control with { Active = active, RetryAtUs = -1,
                PendingCause = item.Data.Code == ReplayControls.Death ? -1 : control.PendingCause,
                ReadyAtUs = ReplayControls.StartedAt(control.ReadyAtUs, active, context.TimeUs) });
            return;
        }
        if ((NeutralizerEvent)item.Data.Code == NeutralizerEvent.Activate) Activate(item.Data.Entity, context);
        else Resolve(item.Data.Entity, context);
    }

    private void Activate(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        if (definition.ReplayProjection && (!row.Active
            || context.TimeUs < ModuleCycle.Due(row.ReadyAtUs, row.RetryAtUs))) return;
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var now = context.TimeUs;
        var distance = space.Distance(source, target);
        var p = module.Neutralizer!;
        var falloff = fitted.Source(entity, 2044, p.Falloff);
        var reason = capacitor.Amount(source, now) < module.CapacitorCost ? EveReason.InsufficientCapacitor
            : !targeting.Contains(source, target) ? EveReason.TargetNotLocked
            : distance > module.Range && (falloff == 0 || distance >= module.Range + 3 * falloff)
                ? EveReason.OutOfRange : EveReason.None;
        if (reason != EveReason.None)
        {
            var active = reason != EveReason.OutOfRange && row.Active;
            var retry = ModuleCycle.RetryAfterFailure(active, now, module.CycleUs);
            rows.Write(entity, row with { Active = active, RetryAtUs = retry });
            context.Emit((int)EveEvent.ActivationFailed, source, target, entity, 0, reason: (int)reason);
            if (active)
                context.Schedule(ModuleCycle.Activation(context.Id, entity, ModuleCycle.Due(row.ReadyAtUs, retry),
                    (int)NeutralizerEvent.Activate));
            return;
        }
        payments.Spend(source, entity, module.CapacitorCost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, module.CapacitorCost);
        var ready = checked(now + module.CycleUs);
        rows.Write(entity, row with
        {
            ReadyAtUs = ready, RetryAtUs = -1, Activations = row.Activations + 1, PendingCause = activation,
        });
        // The admitted slice excludes repairs; reuse the post-activation phase without changing old phase ids.
        context.Schedule(new(now, EvePhases.Id(EvePhase.ActivationRepair), entity.Index, context.Id,
            (int)NeutralizerEvent.Resolve, entity, 0, 0));
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, (int)NeutralizerEvent.Activate));
    }

    private void Resolve(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var p = module.Neutralizer!;
        if (definition.ReplayProjection && row.PendingCause < 0) return;
        var amount = fitted.Source(entity, 97, p.Amount);
        var falloff = fitted.Source(entity, 2044, p.Falloff);
        var distance = space.Distance(source, target);
        var excess = distance <= module.Range ? 0 : (distance - module.Range) / falloff;
        var multiplier = excess == 0 ? 1 : DetMath.Pow(0.5, excess * excess);
        var before = capacitor.Amount(target, context.TimeUs);
        var applied = Math.Min(amount * fitted.Hull(target, 2045,
            definition.Ships[module.Target].EnergyResistance) * multiplier, before);
        payments.Spend(target, entity, applied);
        rows.Write(entity, row with
        {
            PendingCause = -1, ResolvedAtUs = context.TimeUs, Requested = amount, Applied = applied,
            SourceAmount = capacitor.Amount(source, context.TimeUs), TargetBefore = before,
            TargetAfter = before - applied, RangeMultiplier = multiplier,
        });
        var resolved = context.Emit((int)EveEvent.EnergyResolved, source, target, entity, applied, row.PendingCause,
            (int)(before == 0 ? EveReason.TargetEmpty : EveReason.None));
        ProjectionFacts.Beam(context, definition, resolved, source, target, entity);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }
    public void Settle(ModuleContext context) { }
}
