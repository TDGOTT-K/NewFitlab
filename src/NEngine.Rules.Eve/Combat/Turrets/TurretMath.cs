using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat.Turrets;

/// <summary>Result of one turret roll, as the frozen TurretShot.</summary>
public readonly record struct TurretShot(bool Hit, bool Wrecking, double Applied);

/// <summary>Frozen TurretMath (rule turret-hit-quality-v1), arithmetic in the original order.</summary>
public static class TurretMath
{
    /// <summary>Frozen Geometry: angular velocity of the target as seen from the source.</summary>
    public static double Angular(in Vec3 position, in Vec3 velocity, in Vec3 targetPosition, in Vec3 targetVelocity,
        out double distance)
    {
        var r = targetPosition - position;
        var v = targetVelocity - velocity;
        distance = r.Length();
        return Vec3.Cross(r, v).Length() / (distance * distance);
    }

    /// <summary>Frozen Chance; returns 0 for the BEYOND_ZERO_FALLOFF limit.</summary>
    public static double Chance(double distance, double angular, double signature, double optimal, double tracking,
        double signatureResolution, double falloff)
    {
        var trackingTerm = angular / tracking * (signatureResolution / signature);
        var excess = DetMath.Max(0, distance - optimal);
        if (excess > 0 && falloff == 0) return 0;
        var range = excess == 0 ? 0 : excess / falloff;
        return DetMath.Pow(.5, trackingTerm * trackingTerm + range * range);
    }

    /// <summary>Frozen Roll: hit below chance; wrecking below 1%; otherwise multiplier = sample + 0.49.</summary>
    public static TurretShot Roll(double chance, double sample, double damage)
    {
        var hit = sample < chance;
        var wreck = hit && sample < .01;
        var multiplier = !hit ? 0 : wreck ? 3 : sample + .49;
        return new(hit, wreck, damage * multiplier);
    }
}
