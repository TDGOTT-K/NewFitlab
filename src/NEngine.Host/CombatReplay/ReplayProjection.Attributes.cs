using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayProjection
{
    private Dictionary<string, double?> CurrentAttributes(EntityId entity, ShipDefinition ship)
    {
        // Report the actual live consumers, including passive neighbours removed by burnout.
        var fit = setup.Fits[ship.Id];
        double Attribute(int id) => fitted.Attribute(entity, fit.Slots[new(1, id)]);
        var shield = defense.Resonances(entity, RepairLayer.Shield);
        var armor = defense.Resonances(entity, RepairLayer.Armor);
        var hull = defense.Resonances(entity, RepairLayer.Hull);
        return new(StringComparer.Ordinal)
        {
            ["maxSpeed"] = Attribute(37),
            ["signatureRadius"] = fitted.Signature(entity),
            ["lockRange"] = fitted.LockRange(entity),
            ["scanResolution"] = Attribute(564),
            ["shield"] = defense.Capacity(entity, RepairLayer.Shield),
            ["armor"] = defense.Capacity(entity, RepairLayer.Armor),
            ["hull"] = defense.Capacity(entity, RepairLayer.Hull),
            ["capacitor"] = capacitor.Capacity(entity),
            ["shieldEmResonance"] = shield.Em,
            ["shieldExResonance"] = shield.Explosive,
            ["shieldKiResonance"] = shield.Kinetic,
            ["shieldThResonance"] = shield.Thermal,
            ["armorEmResonance"] = armor.Em,
            ["armorExResonance"] = armor.Explosive,
            ["armorKiResonance"] = armor.Kinetic,
            ["armorThResonance"] = armor.Thermal,
            ["hullEmResonance"] = hull.Em,
            ["hullExResonance"] = hull.Explosive,
            ["hullKiResonance"] = hull.Kinetic,
            ["hullThResonance"] = hull.Thermal,
        };
    }
}
