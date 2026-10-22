using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Rules.Eve.Combat.Fitted;

internal static class LiveHullAdmission
{
    internal static LiveSourceSlots Build(CompiledFit fit)
    {
        int[] attributes = [263, 265, 9, 479, 482, 55, 271, 272, 273, 274, 267, 268, 269, 270,
            113, 111, 109, 110, 2045, 2253, 208, 209, 210, 211, 2112];
        var slots = new int[attributes.Length];
        for (var i = 0; i < slots.Length; i++) slots[i] = fit.Slots[new(1, attributes[i])];
        return new(attributes, slots);
    }

    // Only capacity-changing fits need additional owned snapshot state; existing controls keep their layout.
    internal static bool ChangesDefenseCapacity(CompiledFit fit)
    {
        var state = new AttributeState(fit.Program!);
        fit.InitializeGuards(state);
        var armor = fit.Slots[new(1, 265)];
        var hull = fit.Slots[new(1, 9)];
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module || item.State == ModuleState.Offline) continue;
            var beforeArmor = state.Get(armor); var beforeHull = state.Get(hull);
            for (var stage = 0; stage < 3; stage++)
                if (item.Index * 3 + stage < fit.Program!.GuardCount)
                    state.SetGuard(item.Index * 3 + stage, false);
            state.Settle();
            if (state.Get(armor) != beforeArmor || state.Get(hull) != beforeHull) return true;
            for (var stage = 0; stage < 3; stage++)
                if (item.Index * 3 + stage < fit.Program!.GuardCount)
                    state.SetGuard(item.Index * 3 + stage, (int)item.State > stage);
            state.Settle();
        }
        return false;
    }
}
