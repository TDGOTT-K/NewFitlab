using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

internal sealed partial class FittedModuleState
{
    private Targeting.TargetingApi targeting = null!;
    private Space.SpaceApi space = null!;

    // Non-weapon commands enter through the binding owner. Failed commands never bind a target,
    // allocate receiver modifiers, enable a cycle or leave a retry behind. Ownership, identity and static
    // receiver/variant admission have already succeeded in Host; mutable prerequisites belong here.
    private void StartTargeted(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var module = Resolve(entity);
        var ordinal = checked((int)item.Data.Token);
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(ordinal);
        var failure = !module.Online ? EveReason.ModuleOffline
            : heat.Burned(entity) ? EveReason.ModuleBurnedOut
            : targeting.Failure(source, target, context.TimeUs);
        if (failure == EveReason.None && !SupportsBinding(entity, module, ordinal))
            failure = EveReason.UnsupportedMechanism;
        if (failure != EveReason.None)
        {
            ProjectionFacts.Command(definition, context, item, source, target, entity, false, failure);
            return;
        }
        targets!.Write(entity, new(ordinal));
        if (!module.HasTarget) Register(entity, Resolve(entity));
        // Keep the original time, order key, target and command-identity tag. The cycle owner emits the
        // accepted outcome and retains its existing capacitor/range/cooldown/retry semantics. This event
        // has the same order key, so it executes before commands with a later key at the same time.
        context.Schedule(item.Data with { Module = EveModules.Id(ReplayControls.Owner(module.Kind)) });
    }

    private bool SupportsBinding(EntityId entity, in FittedModule module, int target)
    {
        // Recheck after earlier commands in this batch: fixed-target owners cannot be retargeted.
        if (module.HasTarget && module.Target != target) return false;
        var sourceBody = space.Read(definition.Ship(module.Ship));
        var targetBody = space.Read(definition.Ship(target));
        var distance = (sourceBody.Position - targetBody.Position).Length();
        var moving = sourceBody.Velocity != Vec3.Zero || targetBody.Velocity != Vec3.Zero;
        if (module.Kind is ModuleKind.SensorDamp or ModuleKind.TrackingDisruption
            && (moving || distance > module.Range)) return false;
        if (module.Kind == ModuleKind.RemoteRepair
            && (distance > module.Range && distance <= module.Range + 3 * module.Falloff
                || module.Falloff != 0 && moving)) return false;
        if (module.Kind == ModuleKind.TrackingDisruption)
            for (var m = 0; m < definition.Modules.Length; m++)
            {
                var other = definition.Module(m);
                if (other != entity && Resolve(other) is { Kind: ModuleKind.TrackingDisruption } disruptor
                    && disruptor.Target == target) return false;
            }
        return true;
    }
}
