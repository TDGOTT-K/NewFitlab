using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Module ids of the combat ruleset. Dense and stable; the ruleset composition lists them in order.</summary>
public enum EveModule
{
    Capacitor = 0,
    Defense = 1,
    Space = 2,
    Targeting = 3,
    Turrets = 4,
    Repairs = 5,
    Missiles = 6,
    Drones = 7,
    Neutralizers = 8,
    Nos = 9,
    Injection = 10,
    Ecm = 11,
    Damp = 12,
    Disruption = 13,
    Warp = 14,
    Web = 15,
    Painter = 16,
}

public static class EveModules
{
    public const int Count = 17;
    public static ModuleId Id(EveModule module) => new((int)module);
}

/// <summary>
/// Frozen analytic recharge (ResourceSystem / RechargeMath.AmountAfterNoLoad, rule anchored-recharge-v4).
/// The amount is a pure function of the last anchor and the query time; anchors move only when the amount is
/// changed by a rule, never by observation or by time steps.
/// </summary>
public static class Recharge
{
    public static double At(double capacity, double seconds, double anchorAmount, long anchorUs, long nowUs)
    {
        if (nowUs == anchorUs) return anchorAmount;
        if (capacity == 0) return 0;
        var fraction = anchorAmount / capacity;
        var elapsed = (nowUs - anchorUs) / 1_000_000d;
        var root = 1 - (1 - DetMath.Sqrt(fraction)) * DetMath.Exp(-5 * elapsed / seconds);
        return capacity * root * root;
    }
}
