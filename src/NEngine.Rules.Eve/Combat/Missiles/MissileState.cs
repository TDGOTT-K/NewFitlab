using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Missiles;

public readonly record struct MissileRow(EntityId Weapon, EntityId Target, Vec3 Position,
    long LaunchUs, long ExpiresUs, long Activation, long Cause);

internal sealed class MissileCodec : IRowCodec<MissileRow>
{
    public void Write(StateWriter w, in MissileRow r)
    {
        w.Int32(r.Weapon.Index); w.Int32(r.Weapon.Generation);
        w.Int32(r.Target.Index); w.Int32(r.Target.Generation);
        w.Double(r.Position.X); w.Double(r.Position.Y); w.Double(r.Position.Z);
        w.Int64(r.LaunchUs); w.Int64(r.ExpiresUs); w.Int64(r.Activation); w.Int64(r.Cause);
    }
}

/// <summary>Last flight observations and totals belong to the launcher, surviving projectile removal.</summary>
public readonly record struct MissileObservation(Vec3 Position, double Speed, double Sample, long LifetimeUs,
    double Signature, double TargetSpeed, double Factor, double Damage, long Impacts, long Expiries, int Flying);

internal sealed class MissileObservationCodec : IRowCodec<MissileObservation>
{
    public void Write(StateWriter w, in MissileObservation r)
    {
        w.Double(r.Position.X); w.Double(r.Position.Y); w.Double(r.Position.Z);
        w.Double(r.Speed); w.Double(r.Sample); w.Int64(r.LifetimeUs);
        w.Double(r.Signature); w.Double(r.TargetSpeed); w.Double(r.Factor); w.Double(r.Damage);
        w.Int64(r.Impacts); w.Int64(r.Expiries); w.Int32(r.Flying);
    }
}

public sealed class MissileApi(ITableView<MissileObservation> observations)
{
    public MissileObservation Read(EntityId weapon) => observations.Read(weapon);
}
