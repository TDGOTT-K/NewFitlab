namespace NEngine.Rules.Eve.Combat;

/// <summary>
/// Damage-type weights that sum to one, exactly as the frozen <c>DamageProfile.Normalize</c> produced them.
/// The only way to obtain one is <see cref="Normalize"/>, so an un-normalized profile cannot reach a rule: the
/// type is the contract, not a comment. Weights stay bit-identical to the oracle because the arithmetic is the
/// frozen one, including its overflow branch.
/// </summary>
public readonly record struct DamageProfile
{
    private DamageProfile(DamageVector weights) => Weights = weights;

    public DamageVector Weights { get; }

    /// <summary>
    /// Frozen <c>DamageProfile.Normalize</c> (ShipMetrics.cs:6-19). Returns false where it threw: a non-finite or
    /// negative weight, or no positive weight at all.
    /// </summary>
    public static bool Normalize(in DamageVector raw, out DamageProfile profile)
    {
        profile = default;
        if (!Weight(raw.Em) || !Weight(raw.Explosive) || !Weight(raw.Kinetic) || !Weight(raw.Thermal)) return false;
        var sum = raw.Em + raw.Explosive + raw.Kinetic + raw.Thermal;
        if (double.IsPositiveInfinity(sum))
        {
            // Each weight is finite but the sum overflows: frozen code scales by the largest weight first.
            var max = System.Math.Max(System.Math.Max(raw.Em, raw.Explosive),
                System.Math.Max(raw.Kinetic, raw.Thermal));
            var scaled = new DamageVector(raw.Em / max, raw.Explosive / max, raw.Kinetic / max, raw.Thermal / max);
            var total = scaled.Em + scaled.Explosive + scaled.Kinetic + scaled.Thermal;
            profile = new(new(scaled.Em / total, scaled.Explosive / total, scaled.Kinetic / total,
                scaled.Thermal / total));
            return true;
        }
        if (sum <= 0) return false;
        profile = new(new(raw.Em / sum, raw.Explosive / sum, raw.Kinetic / sum, raw.Thermal / sum));
        return true;
    }

    /// <summary>Frozen <c>DamageVector.From(amount, profile)</c>.</summary>
    public DamageVector Of(double amount) => Weights.Scale(amount);

    private static bool Weight(double w) => double.IsFinite(w) && w >= 0;
}
