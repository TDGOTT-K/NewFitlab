using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat.Missiles;

/// <summary>User decision #147: Pyfa's linear acceleration integral and modern explosion exponent.</summary>
public static class MissileMath
{
    public static double Distance(MissilePayload p, double seconds)
    {
        var acceleration = Math.Min(p.FlightSeconds, p.Mass * p.Agility / 1_000_000);
        return seconds < acceleration ? p.MaxVelocity * (seconds * seconds / (2 * acceleration))
            : p.MaxVelocity * (seconds - acceleration / 2);
    }

    public static double Speed(MissilePayload p, double seconds) => p.MaxVelocity
        * Math.Min(1, seconds / Math.Min(p.FlightSeconds, p.Mass * p.Agility / 1_000_000));

    public static double Application(MissilePayload p, double signature, double speed)
    {
        var size = signature / p.ExplosionRadius;
        var limit = Math.Min(1, size);
        return speed == 0 ? limit
            : Math.Min(limit, DetMath.Pow(p.ExplosionVelocity * size / speed, p.ReductionFactor));
    }

    public static double AccelerationSeconds(MissileParameters p) =>
        Math.Min(p.FlightSeconds, p.Mass * p.Agility / 1_000_000);

    public static double Distance(MissileParameters p, double seconds)
    {
        var acceleration = AccelerationSeconds(p);
        return seconds < acceleration
            ? p.MaxVelocity * (seconds * seconds / (2 * acceleration))
            : p.MaxVelocity * (seconds - acceleration / 2);
    }

    public static double Speed(MissileParameters p, double seconds) =>
        p.MaxVelocity * Math.Min(1, seconds / AccelerationSeconds(p));

    public static long LifetimeUs(double seconds, double sample) =>
        checked(((long)seconds + (sample < seconds - (long)seconds ? 1 : 0)) * 1_000_000);

    public static double Application(MissileParameters p, double signature, double speed)
    {
        var size = signature / p.ExplosionRadius;
        var limit = Math.Min(1, size);
        return speed == 0 ? limit
            : Math.Min(limit, DetMath.Pow(p.ExplosionVelocity * size / speed, p.ReductionFactor));
    }

    /// <summary>Actual Pyfa module.missileMaxRangeData tuple; radius bonus is static range only.</summary>
    public static (double Lower, double Higher, double HigherChance) MaxRange(MissileParameters p)
    {
        var time = PyfaUnerr(p.FlightSeconds + p.LaunchRadius / p.MaxVelocity);
        var lower = (long)time;
        var higher = lower + (time == lower ? 0 : 1);
        return (Math.Max(0, RangeDistance(p, lower) - p.LaunchRadius),
            Math.Max(0, RangeDistance(p, higher) - p.LaunchRadius),
            time - lower);
    }

    private static double RangeDistance(MissileParameters p, double seconds)
    {
        var acceleration = Math.Min(seconds, p.Mass * p.Agility / 1_000_000);
        return p.MaxVelocity * (acceleration / 2 + seconds - acceleration);
    }

    // eos/utils/float.py retains seven significant decimal digits before floor/ceil.
    private static double PyfaUnerr(double value)
    {
        var magnitude = value;
        var factor = 1_000_000d;
        while (magnitude >= 10) { magnitude /= 10; factor /= 10; }
        while (magnitude < 1) { magnitude *= 10; factor *= 10; }
        return DetMath.RoundEven(value * factor) / factor;
    }
}
