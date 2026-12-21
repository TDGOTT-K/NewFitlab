using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat.Missiles;

/// <summary>Pyfa 075d5c4 missile range and application equations, kept independent of flight state.</summary>
public static class MissileMath
{
    public static double AccelerationTime(double flightTime, double mass, double agility) =>
        DetMath.Min(flightTime, mass * agility / 1_000_000d);

    /// <summary>Distance integrated from a linear speed ramp from zero to max velocity.</summary>
    public static double DistanceAt(double time, double maxVelocity, double accelerationTime)
    {
        if (time <= accelerationTime)
            return maxVelocity * time * time / (2 * accelerationTime);
        return maxVelocity * (time - accelerationTime / 2);
    }

    public static double Range(double flightTime, double maxVelocity, double mass, double agility)
    {
        var acceleration = AccelerationTime(flightTime, mass, agility);
        return DistanceAt(flightTime, maxVelocity, acceleration);
    }

    /// <summary>Pyfa argument order for the static maximum-range calculation.</summary>
    public static double CalculateRange(double maxVelocity, double mass, double agility, double flightTime) =>
        Range(flightTime, maxVelocity, mass, agility);

    /// <summary>EVE University quantizes a fractional flight time with one launch-time Bernoulli draw.</summary>
    public static long LifetimeSeconds(double flightTime, double sample)
    {
        var lower = (long)DetMath.Floor(flightTime);
        return lower + (sample < flightTime - lower ? 1 : 0);
    }

    public static double ApplicationMultiplier(double signatureRadius, double targetSpeed,
        double explosionRadius, double explosionVelocity, double damageReductionFactor)
    {
        var size = signatureRadius / explosionRadius;
        var speed = targetSpeed == 0 ? 1 :
            DetMath.Pow(explosionVelocity * signatureRadius / (explosionRadius * targetSpeed),
                damageReductionFactor);
        return DetMath.Min(1, DetMath.Min(size, speed));
    }
}
