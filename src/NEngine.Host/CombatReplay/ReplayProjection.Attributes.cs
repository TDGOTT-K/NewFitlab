using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayProjection
{
    private Dictionary<string, double?> CurrentAttributes(EntityId entity, ShipDefinition ship)
    {
        // These are the admitted current defense/recharge definitions used by the combat modules.
        // The slice does not cycle hardeners or mutate these capabilities after admission.
        // Settled fitted slots supply the capabilities that existing runtime effects can change.
        var fit = setup.Fits[ship.Id];
        double Attribute(int id) => fitted.Attribute(entity, fit.Slots[new(1, id)]);
        return new(StringComparer.Ordinal)
        {
            ["maxSpeed"] = Attribute(37),
            ["signatureRadius"] = fitted.Signature(entity),
            ["lockRange"] = fitted.LockRange(entity),
            ["scanResolution"] = Attribute(564),
            ["shield"] = defense.Capacity(entity, RepairLayer.Shield),
            ["armor"] = defense.Capacity(entity, RepairLayer.Armor),
            ["hull"] = defense.Capacity(entity, RepairLayer.Hull),
            ["capacitor"] = ship.Capacitor.Capacity,
            ["shieldEmResonance"] = ship.Shield.Resonances.Em,
            ["shieldExResonance"] = ship.Shield.Resonances.Explosive,
            ["shieldKiResonance"] = ship.Shield.Resonances.Kinetic,
            ["shieldThResonance"] = ship.Shield.Resonances.Thermal,
            ["armorEmResonance"] = ship.Armor.Resonances.Em,
            ["armorExResonance"] = ship.Armor.Resonances.Explosive,
            ["armorKiResonance"] = ship.Armor.Resonances.Kinetic,
            ["armorThResonance"] = ship.Armor.Resonances.Thermal,
            ["hullEmResonance"] = ship.Hull.Resonances.Em,
            ["hullExResonance"] = ship.Hull.Resonances.Explosive,
            ["hullKiResonance"] = ship.Hull.Resonances.Kinetic,
            ["hullThResonance"] = ship.Hull.Resonances.Thermal,
        };
    }
}
