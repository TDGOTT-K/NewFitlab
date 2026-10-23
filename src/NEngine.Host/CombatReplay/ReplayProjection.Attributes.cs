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
        var baseline = infos[ship.Id].Base;
        var cur = new Dictionary<string, double?>(StringComparer.Ordinal);
        void Add(string name, double? value)
        {
            if (value != baseline[name]) cur.Add(name, value);
        }
        Add("maxSpeed", Attribute(37));
        Add("signatureRadius", fitted.Signature(entity));
        Add("lockRange", fitted.LockRange(entity));
        Add("scanResolution", Attribute(564));
        Add("shield", defense.Capacity(entity, RepairLayer.Shield));
        Add("armor", defense.Capacity(entity, RepairLayer.Armor));
        Add("hull", defense.Capacity(entity, RepairLayer.Hull));
        Add("capacitor", capacitor.Capacity(entity));
        Add("shieldEmResonance", shield.Em);
        Add("shieldExResonance", shield.Explosive);
        Add("shieldKiResonance", shield.Kinetic);
        Add("shieldThResonance", shield.Thermal);
        Add("armorEmResonance", armor.Em);
        Add("armorExResonance", armor.Explosive);
        Add("armorKiResonance", armor.Kinetic);
        Add("armorThResonance", armor.Thermal);
        Add("hullEmResonance", hull.Em);
        Add("hullExResonance", hull.Explosive);
        Add("hullKiResonance", hull.Kinetic);
        Add("hullThResonance", hull.Thermal);
        return cur;
    }
}
