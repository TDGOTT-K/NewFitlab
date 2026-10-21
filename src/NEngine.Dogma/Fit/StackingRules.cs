using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>Who is stacking-penalized and which modifiers penalize each other. All of the policy lives here;
/// calibrate it against cases, and record each change in cases/DEVIATIONS.md.</summary>
public static class StackingRules
{
    private const int CategoryModule = 7, CategoryDrone = 18, CategoryFighter = 87;

    /// <summary>Prop-mod velocity bonuses only stack against each other.</summary>
    public const int PropulsionGroup = 100;

    /// <summary>Only modules, drones and fighters are penalized; hulls, skills, implants, boosters,
    /// subsystems and charges are not. Applies to multiplicative operations on non-stackable attributes
    /// (the kernel checks stackability).</summary>
    public static bool Penalized(FitItem source, ModifierOperation op)
        => source.CategoryId is CategoryModule or CategoryDrone or CategoryFighter
           && op is ModifierOperation.PreMultiply or ModifierOperation.PreDivide or ModifierOperation.PostMultiply
               or ModifierOperation.PostDivide or ModifierOperation.PostPercent;

    /// <summary>Modifiers stack-penalize each other only within the same group. Default: one group per
    /// multiplicative stage (pre, post, percent). Initial reactive armor and Damage Control share pre;
    /// ordinary armor resistance modules use post/percent and do not penalize reactive armor.</summary>
    public static int Group(ModifierOperation op) => op switch
    {
        ModifierOperation.PreMultiply or ModifierOperation.PreDivide => 0,
        ModifierOperation.PostMultiply or ModifierOperation.PostDivide => 1,
        _ => 2,
    };

    /// <summary>Contextual edge overrides; null retains the default operation-stage group.</summary>
    /// <remarks>
    /// #752: frozen53ac's loaded-probe trace places launcher4162 (846 -> 1371, PostPercent)
    /// beside launcher12838 (6118 -> 1371, PostMultiply). With operands10 and1.12,
    /// the former receives rank1, not a separate percent-stage rank0.
    /// Move only12838, preserving4162's existing percent competition with5399 (1907 -> 1371)
    /// even when the neutral6118 operand is1. Other percent groups stay unchanged.
    /// Effect12839's independent deviation1372 retains its original post-multiply group.
    /// Skill-owned modifiers remain ineligible under Penalized; this changes competition,
    /// not eligibility, selectors, operand values or operation ordering.
    /// EdgeSink records this override for compilation and explanation alike;
    /// an explicitly supplied edge group still takes precedence.
    /// </remarks>
    internal static int? GroupOverride(ModifierOperation op, int effectId, int targetAttribute)
    {
        if (op == ModifierOperation.PostMultiply && effectId == 12838 && targetAttribute == 1371)
            return Group(ModifierOperation.PostPercent);
        return null;
    }
}
