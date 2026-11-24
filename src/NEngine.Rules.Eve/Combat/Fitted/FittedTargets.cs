using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

internal readonly record struct FittedTarget(int Ordinal);
internal sealed class FittedTargetCodec : IRowCodec<FittedTarget>
{
    public void Write(StateWriter writer, in FittedTarget row) => writer.Int32(row.Ordinal);
}

internal sealed partial class FittedModuleState
{
    private TableWriter<FittedTarget>? targets;

    private FittedModule Resolve(EntityId entity)
    {
        var module = definition.ModuleOf(entity);
        return targets is null ? module : module with { Target = targets.Read(entity).Ordinal };
    }

    private void Register(EntityId entity, in FittedModule module)
    {
        if (module.Kind == ModuleKind.MicroJumpDrive)
        {
            var ship = definition.Ship(module.Ship);
            var slot = definition.Ships[module.Ship].Fitted!.SignatureSlot;
            handles.Write(entity, new(attributes.AddDynamic(ship, slot, "micro-jump/552",
                Kernel.Attributes.ModifierOperation.PostPercent, false, 0, 0), default, default));
            return;
        }
        if (!module.HasTarget || module.Kind is not (ModuleKind.SensorDamp or ModuleKind.WarpDisruption
            or ModuleKind.StasisWeb or ModuleKind.TargetPainter)) return;
        var target = definition.Ship(module.Target);
        var fit = definition.Ships[module.Target].Fitted!;
        var row = module.Kind switch
        {
            ModuleKind.SensorDamp => new FittedHandles(Percent(target, fit.RangeSlot, "damp-range"),
                Percent(target, fit.ScanSlot, "damp-scan"), default),
            ModuleKind.StasisWeb => new FittedHandles(Percent(target, fit.SpeedSlot, "stasis-web/37"),
                default, default),
            ModuleKind.TargetPainter => new FittedHandles(Percent(target, fit.SignatureSlot, "target-painter/552"),
                default, default),
            _ => new FittedHandles(attributes.AddDynamic(target, fit.WarpSlot, "warp-disruption/104",
                Kernel.Attributes.ModifierOperation.ModAdd, false, 0, 0), default, default),
        };
        handles.Write(entity, row);
    }
}
