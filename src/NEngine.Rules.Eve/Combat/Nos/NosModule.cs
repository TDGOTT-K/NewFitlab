using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Nos;

/// <summary>Paid cycle and last NOS delivery retained for observations, snapshots and deterministic replay.</summary>
public readonly record struct NosRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long PendingCause, long ResolvedAtUs, double Requested, double Applied, double SourceBefore,
    double SourceAfter, double TargetBefore, double TargetAfter, double RangeMultiplier, bool ConditionSatisfied);

internal sealed class NosCodec : IRowCodec<NosRow>
{
    public void Write(StateWriter writer, in NosRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations);
        writer.Int64(row.PendingCause);
        writer.Int64(row.ResolvedAtUs);
        writer.Double(row.Requested);
        writer.Double(row.Applied);
        writer.Double(row.SourceBefore);
        writer.Double(row.SourceAfter);
        writer.Double(row.TargetBefore);
        writer.Double(row.TargetAfter);
        writer.Double(row.RangeMultiplier);
        writer.Int32(row.ConditionSatisfied ? 1 : 0);
    }
}

public sealed class NosApi(ITableView<NosRow> rows)
{
    public NosRow Read(EntityId module) => rows.Read(module);
}

public sealed class NosFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Nos);
    public ISimulationModule Create() => new NosModule(definition);
}

internal enum NosEvent { Activate = 1, Resolve }

/// <summary>Ordinary fitted NOS: payment precedes amount eligibility and conservative energy transfer.</summary>
internal sealed class NosModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<NosRow> rows = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private SpaceApi space = null!;
    private TargetingApi targeting = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new NosCodec());
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            ref readonly var module = ref definition.Modules[i];
            if (module.Kind != ModuleKind.Nos) continue;
            var entity = definition.Module(i);
            rows.Write(entity, new(module.Active, 0, -1, 0, -1, -1, 0, 0, 0, 0, 0, 0, 0, false));
            if (module.Active && (module.HasTarget || module.Kind == ModuleKind.LocalRepair))
                context.Schedule(ModuleCycle.Activation(context.Id, entity, 0, (int)NosEvent.Activate));
        }
        context.Publish(new NosApi(rows.View));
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
        if ((NosEvent)item.Data.Code == NosEvent.Activate) Activate(item.Data.Entity, context);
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
        var p = module.Nos!;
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
                    (int)NosEvent.Activate));
            return;
        }
        payments.Spend(source, entity, module.CapacitorCost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, module.CapacitorCost);
        var ready = checked(now + module.CycleUs);
        rows.Write(entity, row with
        {
            ReadyAtUs = ready, RetryAtUs = -1, Activations = row.Activations + 1, PendingCause = activation,
        });
        context.Schedule(new(now, EvePhases.Id(EvePhase.ActivationRepair), entity.Index, context.Id,
            (int)NosEvent.Resolve, entity, 0, 0));
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, (int)NosEvent.Activate));
    }

    private void Resolve(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        if (definition.ReplayProjection && row.PendingCause < 0) return;
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var p = module.Nos!;
        var amount = fitted.Source(entity, 90, p.Amount);
        var falloff = fitted.Source(entity, 2044, p.Falloff);
        var distance = space.Distance(source, target);
        var excess = distance <= module.Range ? 0 : (distance - module.Range) / falloff;
        var multiplier = excess == 0 ? 1 : DetMath.Pow(0.5, excess * excess);
        var sourceBefore = capacitor.Amount(source, context.TimeUs);
        var targetBefore = capacitor.Amount(target, context.TimeUs);
        var eligible = sourceBefore < targetBefore;
        var headroom = capacitor.Capacity(source) - sourceBefore;
        var requested = amount * fitted.Hull(target, 2045,
            definition.Ships[module.Target].EnergyResistance) * multiplier;
        var applied = eligible ? Math.Min(requested, Math.Min(targetBefore, headroom)) : 0;
        payments.Spend(target, entity, applied);
        payments.Gain(source, entity, applied);
        rows.Write(entity, row with
        {
            PendingCause = -1, ResolvedAtUs = context.TimeUs, Requested = amount, Applied = applied,
            SourceBefore = sourceBefore, SourceAfter = sourceBefore + applied, TargetBefore = targetBefore,
            TargetAfter = targetBefore - applied, RangeMultiplier = multiplier, ConditionSatisfied = eligible,
        });
        var resolved = context.Emit((int)EveEvent.EnergyResolved, source, target, entity, applied, row.PendingCause,
            (int)(eligible ? EveReason.None : EveReason.NosAmountCondition));
        ProjectionFacts.Beam(context, definition, resolved, source, target, entity);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }
    public void Settle(ModuleContext context) { }
}
