using NEngine.Kernel.Determinism;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Rules.Eve.Combat.Drones;

/// <summary>
/// Runtime-only anchored motion: unchanged guidance retains its original integration interval, as in
/// frozen MotionSystem.Reconcile/Sample. Fixed-target fixtures keep their existing bitwise integrator.
/// The displacement integral uses the native velocity-plus-acceleration form and its short-interval series.
/// </summary>
internal static class DroneMotion
{
    public static SpaceRow Sample(DroneMotionAnchor anchor, DroneRuntimeParameters parameters, long now)
    {
        var seconds = (now - anchor.TimeUs) / 1_000_000d;
        var response = parameters.Inertia * parameters.Mass / 1_000_000;
        var x = seconds / response;
        var fraction = x < .001 ? x * (1 + x * (-.5 + x * (1d / 6 + x * (-1d / 24 + x / 120))))
            : 1 - DetMath.Exp(-x);
        var integrated = x < .001 ? seconds * x * (.5 + x * (-1d / 6 + x * (1d / 24
            + x * (-1d / 120 + x / 720)))) : seconds - response * fraction;
        var delta = anchor.DesiredVelocity - anchor.Velocity;
        var position = anchor.Position + anchor.Velocity * seconds + delta * integrated;
        var velocity = anchor.Velocity + delta * fraction;
        if (!Finite(position) || !Finite(velocity)) throw new ArithmeticException("Non-finite drone motion state.");
        return new(position, velocity);
    }

    public static DroneRow Reconcile(DroneRow row, SpaceRow body, long now, bool reset = false) =>
        !reset && row.Motion.DesiredVelocity == row.DesiredVelocity ? row
            : row with { Motion = new(now, body.Position, body.Velocity, row.DesiredVelocity) };

    private static bool Finite(Vec3 vector) =>
        double.IsFinite(vector.X) && double.IsFinite(vector.Y) && double.IsFinite(vector.Z);
}
