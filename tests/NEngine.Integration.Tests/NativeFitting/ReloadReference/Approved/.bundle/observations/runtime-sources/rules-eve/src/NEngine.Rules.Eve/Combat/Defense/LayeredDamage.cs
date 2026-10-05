using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat.Defense;

/// <summary>Hitpoints of the three layers after a resolution.</summary>
public readonly record struct LayerHitpoints(double Shield, double Armor, double Hull)
{
    public double Total => Shield + Armor + Hull;
}

/// <summary>
/// Frozen LayeredDamage.Apply (rule proportional-no-bleed-v1), line for line. Each layer consumes the share of
/// the remaining raw packet it can absorb; nothing bleeds through a layer that still has hitpoints.
/// </summary>
public static class LayeredDamage
{
    public static LayerHitpoints Apply(in LayerHitpoints before, in DamageVector shieldResonance,
        in DamageVector armorResonance, in DamageVector hullResonance, DamageVector incoming)
    {
        if (before.Hull == 0) return before;
        var shield = Layer(before.Shield, shieldResonance, ref incoming);
        var armor = Layer(before.Armor, armorResonance, ref incoming);
        var hull = Layer(before.Hull, hullResonance, ref incoming);
        return new(shield, armor, hull);
    }

    private static double Layer(double hitpoints, in DamageVector resonance, ref DamageVector remaining)
    {
        var projected = remaining.Multiply(resonance);
        var total = projected.Total;
        // An absent layer passes the whole raw packet; a present immune layer consumes it without HP loss.
        var fraction = hitpoints == 0 ? 0 : total == 0 ? 1 : DetMath.Min(1, hitpoints / total);
        var applied = projected.Scale(fraction);
        var depleted = hitpoints > 0 && total >= hitpoints;
        var after = depleted ? 0 : DetMath.Max(0, hitpoints - applied.Total);
        remaining = remaining.Scale(1 - fraction);
        return after;
    }
}
