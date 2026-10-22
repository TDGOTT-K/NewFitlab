using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Missiles;

namespace NEngine.Rules.Eve.Combat.Fitted;

public sealed partial class FittedApi
{
    public MissilePayload Missile(EntityId entity)
    {
        var module = Resolve(entity);
        var baseline = MissilePayload.Admitted(module);
        if (module.LiveSource?.Charge is not { } charge) return baseline;
        var ship = definition.Ship(module.Ship);
        double Read(int index) => Attribute(ship, charge.Slots[index]);
        var profile = new DamageVector(Read(0), Read(1), Read(2), Read(3));
        var total = profile.Total;
        return new(total * Source(entity, 64, 1), new(profile.Em / total, profile.Explosive / total,
            profile.Kinetic / total, profile.Thermal / total), Read(4), Read(5) / 1000, Read(6), Read(7),
            Read(8), Read(9), Read(10));
    }
}
