using System;
using NEngine.Kernel.Determinism;

namespace NEngine.Dogma.Fit;

/// <summary>Approved #147 explosion application, conditional on impact and before target resistances.</summary>
public static class MissileApplicationMath
{
    /// <summary>Admitted positive explosion/signature values and nonnegative absolute target speed (SI).</summary>
    public static double Factor(double explosionRadius, double explosionVelocity, double reductionFactor,
        double signature, double speed)
    {
        var size = signature / explosionRadius;
        var limit = Math.Min(1, size);
        return speed == 0 ? limit
            : Math.Min(limit, DetMath.Pow(explosionVelocity * size / speed, reductionFactor));
    }
}
