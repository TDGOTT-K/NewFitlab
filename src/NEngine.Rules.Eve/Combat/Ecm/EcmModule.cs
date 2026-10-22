using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Ecm;

public sealed class EcmFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Ecm);
    public ISimulationModule Create() => new EcmModule(definition);
}

internal enum EcmEvent { Activate = 1, Expire }

/// <summary>One fitted racial jammer: only paid activations draw, misses still consume their paid cycle.</summary>
internal sealed class EcmModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<EcmRow> rows = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private SpaceApi space = null!;
    private TargetingApi targeting = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new EcmCodec());
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            ref readonly var module = ref definition.Modules[i];
            if (module.Kind != ModuleKind.Ecm) continue;
            var entity = definition.Module(i);
            rows.Write(entity, new(module.Active, 0, -1, 0, -1, 0, 0, false, 0, 0, 0, -1, false));
            if (module.Active && (module.HasTarget || module.Kind == ModuleKind.LocalRepair))
                context.Schedule(ModuleCycle.Activation(context.Id, entity, 0, (int)EcmEvent.Activate));
        }
        context.Publish(new EcmApi(definition, rows.View));
    }

    private FittedApi fitted = null!;

    public void Bind(ModuleContext context)
    {
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        context.Api<EcmApi>(EveModules.Id(EveModule.Ecm)).Bind(fitted);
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
                ReadyAtUs = ReplayControls.StartedAt(control.ReadyAtUs, active, context.TimeUs) });
            if (!active) EndEffect(item.Data.Entity, EveReason.SourceDeactivated, context);
            return;
        }
        var entity = item.Data.Entity;
        if ((EcmEvent)item.Data.Code == EcmEvent.Activate) Activate(entity, context);
        else
        {
            var row = rows.Read(entity);
            if (definition.ReplayProjection)
            {
                // Lifecycle cleanup already ended the effect; an old paid expiry is not another end.
                // A refreshed jam may also outlive this historical expiry.
                if (row.ExpiresAtUs <= context.TimeUs) EndEffect(entity, EveReason.Expired, context);
                return;
            }
            if (row.ExpiresAtUs <= context.TimeUs) rows.Write(entity, row with { EffectActive = false });
            var module = fitted.Resolve(entity);
            context.Emit((int)EveEvent.EffectEnded, definition.Ship(module.Ship), definition.Ship(module.Target),
                entity, 0, reason: (int)EveReason.Expired);
        }
    }

    private void EndEffect(EntityId entity, EveReason reason, ModuleContext context)
    {
        var row = rows.Read(entity);
        if (!row.EffectActive) return;
        rows.Write(entity, row with { EffectActive = false });
        var module = fitted.Resolve(entity);
        context.Emit((int)EveEvent.EffectEnded, definition.Ship(module.Ship), definition.Ship(module.Target),
            entity, 0, reason: (int)reason);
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
        var p = module.Ecm!;
        var falloff = fitted.Source(entity, 2044, p.Falloff);
        var distance = space.Distance(source, target);
        var reason = capacitor.Amount(source, now) < module.CapacitorCost ? EveReason.InsufficientCapacitor
            : targeting.Failure(source, target);
        if (reason == EveReason.None && distance > module.Range + 3 * falloff) reason = EveReason.OutOfRange;
        if (reason != EveReason.None)
        {
            var retry = ModuleCycle.RetryAfterFailure(row.Active, now, module.CycleUs);
            rows.Write(entity, row with { RetryAtUs = retry });
            context.Emit((int)EveEvent.ActivationFailed, source, target, entity, 0, reason: (int)reason);
            context.Schedule(ModuleCycle.Activation(context.Id, entity, ModuleCycle.Due(row.ReadyAtUs, retry),
                (int)EcmEvent.Activate));
            return;
        }
        payments.Spend(source, entity, module.CapacitorCost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, module.CapacitorCost);
        var ready = checked(now + module.CycleUs);
        var receiver = definition.Ships[module.Target].EcmReceiver!;
        var strengthAttribute = receiver.Channel switch
            { SensorChannel.Radar => 241, SensorChannel.Ladar => 239, SensorChannel.Magnetometric => 240, _ => 238 };
        var jam = fitted.Source(entity, strengthAttribute, p.Strength(receiver.Channel));
        var sensorAttribute = receiver.Channel switch
            { SensorChannel.Radar => 208, SensorChannel.Ladar => 209, SensorChannel.Magnetometric => 210, _ => 211 };
        var sensor = fitted.Hull(target, sensorAttribute, receiver.Strength);
        var excess = distance <= module.Range ? 0 : (distance - module.Range) / falloff;
        var rangeMultiplier = excess == 0 ? 1 : DetMath.Pow(0.5, excess * excess);
        var chance = Math.Min(1, jam * fitted.Hull(target, 2253, receiver.Multiplier) * rangeMultiplier / sensor);
        var sample = module.HitSample!.Sample(row.Activations + 1);
        var applied = receiver.Allowed && sample < chance;
        rows.Write(entity, row with
        {
            ReadyAtUs = ready, RetryAtUs = -1, Activations = row.Activations + 1, AttemptAtUs = now,
            Chance = chance, Sample = sample, Applied = applied, JamStrength = jam, SensorStrength = sensor,
            RangeMultiplier = rangeMultiplier, ExpiresAtUs = applied ? ready : -1, EffectActive = applied,
        });
        context.Emit((int)EveEvent.EffectAttempted, source, target, entity, chance, activation,
            (int)(!receiver.Allowed ? EveReason.Immune : applied ? EveReason.None : EveReason.ChanceFailed));
        if (applied)
        {
            context.Emit((int)EveEvent.EffectStarted, source, target, entity, 0, activation);
            // Expiry follows this boundary's new attempt in the frozen experiment, including continuous success.
            context.Schedule(new(ready, EvePhases.Id(EvePhase.ActivationRepair), entity.Index, context.Id,
                (int)EcmEvent.Expire, entity, 0, 0));
        }
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, (int)EcmEvent.Activate));
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }
    public void Settle(ModuleContext context) { }
}
