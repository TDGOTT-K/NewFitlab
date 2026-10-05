using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat;

/// <summary>Frozen <c>Vec3</c> arithmetic as a value type. Length is IEEE sqrt of the ordered sum of squares.</summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public static Vec3 Zero => default;
    public static Vec3 operator +(in Vec3 a, in Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(in Vec3 a, in Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(in Vec3 a, double b) => new(a.X * b, a.Y * b, a.Z * b);
    public double Length() => DetMath.Sqrt(X * X + Y * Y + Z * Z);

    /// <summary>Frozen cross product component order (TurretMath.Geometry).</summary>
    public static Vec3 Cross(in Vec3 r, in Vec3 v) =>
        new(r.Y * v.Z - r.Z * v.Y, r.Z * v.X - r.X * v.Z, r.X * v.Y - r.Y * v.X);
}

/// <summary>
/// The frozen engine sorts many identities as ordinal strings of decimal event sequences ("repair-103" before
/// "repair-95"). This maps a non-negative sequence to an int64 whose numeric order equals that string order,
/// so rules keep integer order keys and still reproduce the oracle exactly.
/// </summary>
public static class DecimalOrdinal
{
    private const int Digits = 17;

    public static long Key(long value)
    {
        Span<int> digits = stackalloc int[Digits];
        var length = 0;
        do
        {
            digits[length++] = (int)(value % 10);
            value /= 10;
        } while (value > 0);
        long key = 0;
        for (var i = 0; i < Digits; i++)
            key = key * 11 + (i < length ? digits[length - 1 - i] + 1 : 0);
        return key;
    }
}

/// <summary>
/// Raised when a run reaches frozen behavior this build has not migrated yet. Never caught: the run stops
/// rather than silently diverging from the oracle. Admission should reject such scenarios once it can tell.
/// </summary>
public sealed class EveCapabilityGapException(string mechanism)
    : Exception("Frozen behavior not migrated: " + mechanism)
{
    public string Mechanism { get; } = mechanism;
}
