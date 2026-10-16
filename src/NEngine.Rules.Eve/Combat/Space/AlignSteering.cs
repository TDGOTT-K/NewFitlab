using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>Owner ruling #630: exponential agility response changes heading, never speed.
/// Normalize the ordinary vector response; exact opposite headings use a deterministic turn plane.</summary>
internal static class AlignSteering
{
    internal static Vec3 Unit(Vec3 vector, Vec3 fallback)
    {
        var length = vector.Length();
        return length == 0 ? fallback : vector * (1 / length);
    }

    internal static Vec3 Turn(Vec3 heading, Vec3 desired, double elapsedResponses)
    {
        if (desired == Vec3.Zero) return heading;
        var fraction = 1 - DetMath.Exp(-elapsedResponses);
        var next = heading + (desired - heading) * fraction;
        if (Vec3.Cross(heading, desired) == Vec3.Zero
            && heading.X * desired.X + heading.Y * desired.Y + heading.Z * desired.Z < 0)
        {
            var axis = Math.Abs(heading.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(0, 1, 0);
            next += Unit(Vec3.Cross(heading, axis), new(0, 1, 0)) * (2 * fraction * (1 - fraction));
        }
        return Unit(next, heading);
    }
}
