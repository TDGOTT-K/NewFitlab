using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>Departure-sampled frozen53ac timing and full-route payment, not a continuous trajectory.</summary>
public static class WarpTravel
{
    public const double AstronomicalUnit = 149_597_870_700;
    public const double MinimumDistance = 150_000;
    public const double MaximumDistance = 1000 * AstronomicalUnit;

    // Native WarpEntry experiment policy, retained explicitly rather than inferred from a mode label.
    public static bool Ready(Vec3 velocity, Vec3 direction, double maximumSpeed)
    {
        var speed = velocity.Length();
        return maximumSpeed > 0 && speed >= maximumSpeed * 0.75
            && (velocity.X * direction.X + velocity.Y * direction.Y + velocity.Z * direction.Z) / speed
                >= 0.9961946980917455; // cos(5 degrees)
    }

    public static double Cost(double mass, double needPerKgAu, double distance) =>
        mass * needPerKgAu * (distance / AstronomicalUnit);

    public static long DurationUs(double distance, double warpAuPerSecond, double maximumSubwarp)
    {
        var acceleration = warpAuPerSecond;
        var deceleration = Math.Min(acceleration / 3, 2);
        var maximum = acceleration * AstronomicalUnit;
        var dropout = Math.Min(maximumSubwarp / 2, 100);
        var threshold = maximum / acceleration + maximum / deceleration;
        var peak = distance < threshold ? distance / (1 / acceleration + 1 / deceleration) : maximum;
        var cruise = distance < threshold ? 0 : (distance - threshold) / peak;
        var seconds = DetMath.Log(peak / acceleration) / acceleration
            + cruise + DetMath.Log(peak / dropout) / deceleration;
        if (!double.IsFinite(seconds) || seconds <= 0 || seconds > 1e9)
            throw new ArithmeticException("Invalid settled warp timing.");
        return checked((long)DetMath.Ceiling(seconds * 1_000_000));
    }
}
