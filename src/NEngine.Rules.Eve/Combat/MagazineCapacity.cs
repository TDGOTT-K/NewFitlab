namespace NEngine.Rules.Eve.Combat;

/// <summary>Whole-charge magazine capacity shared by fitted combat admission and Host projections.</summary>
public static class MagazineCapacity
{
    /// <summary>Returns the decimal floor of fitted magazine volume divided by fitted charge volume.</summary>
    /// <param name="capacity">Fitted magazine volume, in cubic metres.</param>
    /// <param name="chargeVolume">Fitted volume of one compatible charge, in cubic metres.</param>
    /// <remarks>
    /// Callers retain ownership of input admission and supply limits. This function only calculates
    /// the count; it does not admit ammunition, change fitted attributes or manage loaded inventory.
    /// Convert each operand before dividing, matching the existing Rules.Eve reload, injection and
    /// station magazine semantics. Flooring a binary quotient first can lose a charge at an integer
    /// boundary: 2.3 / 0.05 is represented below 46 even though the decimal magazine holds 46 charges.
    /// Invalid decimal conversions, division by zero and counts outside Int32 remain failures rather
    /// than being clamped or replaced with invented capacity values.
    /// </remarks>
    public static int FromVolumes(double capacity, double chargeVolume)
    {
        var magazine = (decimal)capacity;
        var charge = (decimal)chargeVolume;
        return checked((int)decimal.Floor(magazine / charge));
    }
}
