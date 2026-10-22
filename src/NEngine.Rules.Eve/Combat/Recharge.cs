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
    Fitted = 6,
    Missiles = 7,
    Drones = 8,
    Neutralizers = 9,
    Nos = 10,
    Injection = 11,
    Ecm = 12,
    Damp = 13,
    Disruption = 14,
    Warp = 15,
    Web = 16,
    Painter = 17,
    RemoteCapacitor = 18,
    Station = 19,
}

public static class EveModules
{
    public const int Count = 20;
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
        var root = 1 - (1 - DetMath.Sqrt(fraction)) * RechargeDecay.Exp(-5 * elapsed / seconds);
        return capacity * root * root;
    }
}
