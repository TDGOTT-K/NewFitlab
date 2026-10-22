using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Rules.Eve.Combat.Fitted;

/// <summary>Cold admission boundary for the unimplemented ordinary armor/hull anchor transition (#726).</summary>
public static class ThermalEligibility
{
    public static int UnprovenCapacityRacks(CompiledFit fit)
    {
        var state = new AttributeState(fit.Program!);
        fit.InitializeGuards(state);
        var armor = fit.Slots[new(1, 265)];
        var hull = fit.Slots[new(1, 9)];
        var mask = 0;
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module || item.State == ModuleState.Offline) continue;
            var rack = Rack(item.Path!);
            if (rack < 0) continue;
            var beforeArmor = state.Get(armor); var beforeHull = state.Get(hull);
            for (var stage = 0; stage < 3; stage++)
                if (item.Index * 3 + stage < fit.Program!.GuardCount)
                    state.SetGuard(item.Index * 3 + stage, false);
            state.Settle();
            if (state.Get(armor) != beforeArmor || state.Get(hull) != beforeHull) mask |= 1 << rack;
            for (var stage = 0; stage < 3; stage++)
                if (item.Index * 3 + stage < fit.Program!.GuardCount)
                    state.SetGuard(item.Index * 3 + stage, (int)item.State > stage);
            state.Settle();
        }
        return mask;
    }

    public static int Rack(string path) => path.Split(':')[0] switch
        { "high" => 0, "med" => 1, "low" => 2, _ => -1 };
}
