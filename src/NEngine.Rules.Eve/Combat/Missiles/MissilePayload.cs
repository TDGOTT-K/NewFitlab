using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Missiles;

// A paid launch owns its fitted packet. Later source burnout cannot rewrite an in-flight missile.
public readonly record struct MissilePayload(double Damage, DamageVector Profile, double MaxVelocity,
    double FlightSeconds, double Mass, double Agility, double ExplosionRadius, double ExplosionVelocity,
    double ReductionFactor)
{
    internal static MissilePayload Admitted(in FittedModule module)
    {
        var p = module.Missile!;
        return new(module.Damage, module.Profile, p.MaxVelocity, p.FlightSeconds, p.Mass, p.Agility,
            p.ExplosionRadius, p.ExplosionVelocity, p.ReductionFactor);
    }
}

internal sealed class MissilePayloadCodec : IRowCodec<MissilePayload>
{
    public void Write(StateWriter w, in MissilePayload p)
    {
        w.Double(p.Damage); w.Double(p.Profile.Em); w.Double(p.Profile.Explosive);
        w.Double(p.Profile.Kinetic); w.Double(p.Profile.Thermal);
        w.Double(p.MaxVelocity); w.Double(p.FlightSeconds); w.Double(p.Mass); w.Double(p.Agility);
        w.Double(p.ExplosionRadius); w.Double(p.ExplosionVelocity); w.Double(p.ReductionFactor);
    }
}
