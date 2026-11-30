using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

/// <summary>Admitted source-family slots, read from the same settled program as hull capabilities.</summary>
public sealed record LiveSourceSlots(int[] Attributes, int[] Slots)
{
    public LiveSourceSlots? Charge { get; init; }
}

internal static class LiveSourceAdmission
{
    internal static LiveSourceSlots Build(CompiledFit fit, FitItem item, ModuleKind kind)
    {
        int[] attributes = kind switch
        {
            ModuleKind.Turret => [51, 6, 54, 64, 160, 158, 620],
            ModuleKind.Missile => [51, 6, 54, 64],
            ModuleKind.LocalRepair or ModuleKind.RemoteRepair => [73, 6, 54, 68, 84, 2044],
            ModuleKind.Neutralizer => [73, 6, 54, 97, 2044],
            ModuleKind.Nos => [73, 6, 54, 90, 2044],
            ModuleKind.Injection => [73, 6, 54],
            ModuleKind.RemoteCapacitor => [73, 6, 54, 90],
            ModuleKind.Ecm => [73, 6, 54, 241, 239, 240, 238, 2044],
            ModuleKind.SensorDamp => [73, 6, 54, 309, 566],
            ModuleKind.TrackingDisruption => [73, 6, 54, 767, 351, 349],
            ModuleKind.WarpDisruption => [73, 6, 54, 105],
            ModuleKind.MicroJumpDrive => [73, 6],
            ModuleKind.Smartbomb => [73, 6, 99, 114],
            ModuleKind.StasisWeb => [73, 6, 54, 20],
            ModuleKind.TargetPainter => [73, 6, 54, 554],
            _ => throw new InvalidOperationException("Unadmitted source family."),
        };
        var slots = new int[attributes.Length];
        for (var i = 0; i < slots.Length; i++)
            slots[i] = fit.Slots.TryGetValue(new(item.Index, attributes[i]), out var slot) ? slot : -1;
        LiveSourceSlots? charge = null;
        if (kind == ModuleKind.Missile)
        {
            int[] ids = [114, 116, 117, 118, 37, 281, 4, 70, 654, 653, 1353];
            var bound = new int[ids.Length];
            for (var i = 0; i < ids.Length; i++) bound[i] = fit.Slots[new(item.Other, ids[i])];
            charge = new(ids, bound);
        }
        return new(attributes, slots) { Charge = charge };
    }
}
