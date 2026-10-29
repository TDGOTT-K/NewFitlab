using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Rules.Eve.Combat.Fitted;

public sealed partial class FittedApi
{
    public double DroneCarrier(DroneDefinition drone, int attribute, double scalar)
    {
        if (drone.Carrier is not { } live) return scalar;
        for (var i = 0; i < live.Attributes.Length; i++)
            if (live.Attributes[i] == attribute) return Attribute(definition.Ship(drone.Owner), live.Slots[i]);
        return scalar;
    }

    // Drone items belong to the carrier's existing program, never to the independent drone body.
    // Legacy DroneFit-only captures have no attached runtime program and retain their sampled values.
    private FittedModule ResolveDrone(EntityId entity, FittedModule module)
    {
        var profile = new DamageVector(Source(entity, 114, 0), Source(entity, 116, 0),
            Source(entity, 117, 0), Source(entity, 118, 0));
        var total = profile.Em + profile.Explosive + profile.Kinetic + profile.Thermal;
        return module with
        {
            Damage = Source(entity, 64, 0) * total,
            Profile = new(profile.Em / total, profile.Explosive / total,
                profile.Kinetic / total, profile.Thermal / total),
            Tracking = Source(entity, 160, module.Tracking),
            SignatureResolution = Source(entity, 620, module.SignatureResolution),
            Falloff = Source(entity, 158, module.Falloff),
        };
    }
}
