namespace NEngine.Scripting;

/// <summary>Shared sampled geometry for admitted replay and script queries.</summary>
internal readonly struct ContactCone(double x, double y, double z, double range, double coneDegrees)
{
    private readonly (double X, double Y, double Z) axis = Scale(x, y, z);
    private readonly double halfAngle = coneDegrees * (Math.PI / 360);

    // The script loops inside its watchdog. Each call across the isolate boundary does fixed work on numbers.
    internal static bool Includes(double x, double y, double z, double range, double coneDegrees,
        double offsetX, double offsetY, double offsetZ) =>
        new ContactCone(x, y, z, range, coneDegrees).Contains(offsetX, offsetY, offsetZ);

    internal bool Contains(double x, double y, double z)
    {
        if (double.Hypot(double.Hypot(x, y), z) > range)
            return false;
        // The apex lies in every cone, and a full sphere needs no angle calculation.
        if ((x == 0 && y == 0 && z == 0) || halfAngle == Math.PI)
            return true;

        // Rescaling preserves direction without overflowing the cross and dot products.
        var point = Scale(x, y, z);
        var crossX = axis.Y * point.Z - axis.Z * point.Y;
        var crossY = axis.Z * point.X - axis.X * point.Z;
        var crossZ = axis.X * point.Y - axis.Y * point.X;
        var dot = axis.X * point.X + axis.Y * point.Y + axis.Z * point.Z;
        return Math.Atan2(double.Hypot(double.Hypot(crossX, crossY), crossZ), dot) <= halfAngle;
    }

    private static (double X, double Y, double Z) Scale(double x, double y, double z)
    {
        var largest = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
        return (x / largest, y / largest, z / largest);
    }
}
