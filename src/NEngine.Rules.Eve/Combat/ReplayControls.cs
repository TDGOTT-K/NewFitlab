using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Cycles;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Opt-in start/stop intents for the fixed-target C1-C8 cycle owners.</summary>
internal static class ReplayControls
{
    internal const int Stop = 90, Start = 91, Death = 92;

    internal static ScheduledEvent Cleanup(ModuleContext context, in DeferredCommand command, int code = Death) =>
        new(new(context.TimeUs, EvePhases.Id(EvePhase.DamageBatch), 0, context.Id, code,
            command.Data.Subject, -1, 0), command.Sequence);

    internal static EveModule Owner(ModuleKind kind) => kind switch
    {
        ModuleKind.LocalRepair or ModuleKind.RemoteRepair => EveModule.Repairs,
        ModuleKind.Neutralizer => EveModule.Neutralizers, ModuleKind.Nos => EveModule.Nos,
        ModuleKind.Injection => EveModule.Injection, ModuleKind.Ecm => EveModule.Ecm,
        ModuleKind.SensorDamp => EveModule.Damp, ModuleKind.TrackingDisruption => EveModule.Disruption,
        ModuleKind.WarpDisruption => EveModule.Warp, ModuleKind.StasisWeb => EveModule.Web,
        ModuleKind.MicroJumpDrive or ModuleKind.Smartbomb => EveModule.Space,
        ModuleKind.TargetPainter => EveModule.Painter, ModuleKind.RemoteCapacitor => EveModule.RemoteCapacitor,
        _ => EveModule.Turrets,
    };

    internal static void Deactivated(CombatDefinition definition, ModuleContext context, EntityId entity,
        bool active)
    {
        if (!definition.ReplayProjection || !active) return;
        var module = context.Api<Fitted.FittedApi>(EveModules.Id(EveModule.Fitted)).Resolve(entity);
        context.Emit((int)ProjectionFact.Deactivated, definition.Ship(module.Ship),
            module.HasTarget ? definition.Ship(module.Target) : EntityId.None, entity, 0,
            reason: (int)EveReason.SourceDeactivated);
    }

    internal static bool Command(CombatDefinition definition, ModuleContext context, in ScheduledEvent item,
        bool active, long readyUs, out bool next)
    {
        var entity = item.Data.Entity;
        var code = item.Data.Code;
        next = active;
        if (!definition.ReplayProjection || code is not (Stop or Start or Death)) return false;
        next = code == Start;
        var module = context.Api<Fitted.FittedApi>(EveModules.Id(EveModule.Fitted)).Resolve(entity);
        var source = definition.Ship(module.Ship);
        var target = module.HasTarget ? definition.Ship(module.Target) : source;
        // A fresh run request clears unpaid backoff, never the paid deadline. Owners reject stale
        // wakeups against the new paid/retry deadline, so an earlier queued retry cannot pay twice.
        if (next && readyUs <= context.TimeUs)
            context.Schedule(ModuleCycle.Activation(context.Id, entity, Math.Max(context.TimeUs, readyUs), 1));
        if (code != Death) ProjectionFacts.Command(definition, context, item, source, target, entity);
        if (!next && active)
            context.Emit((int)ProjectionFact.Deactivated, source, target, entity, 0,
                reason: (int)EveReason.SourceDeactivated);
        return true;
    }

    internal static long StartedAt(long readyUs, bool active, long timeUs) =>
        active && readyUs == 0 ? timeUs : readyUs;
}
