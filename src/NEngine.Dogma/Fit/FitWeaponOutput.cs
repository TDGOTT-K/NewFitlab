using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Supported damage calculations, selected from the item's SDE declarations during compilation.</summary>
public enum WeaponOutputKind : byte { None, Turret, Missile, Drone }

internal static class FitWeaponOutput
{
    private const int DroneCategory = 18;

    public static (bool Turret, bool Launcher) Hardpoints(StaticData data, in TypeRow type)
        => (HasEffect(data, type, 42), HasEffect(data, type, 40));

    public static WeaponOutputKind Classify(StaticData data, in TypeRow type, ItemKind kind, int? charge)
    {
        if (kind == ItemKind.Drone && type.CategoryId == DroneCategory) return WeaponOutputKind.Drone;
        if (kind != ItemKind.Module) return WeaponOutputKind.None;
        var markers = Hardpoints(data, type);
        // Conventional turrets declare multiplier 64 and targetAttack/projectileFired; mining/special attacks do not.
        if (markers.Turret && data.TryGetTypeAttribute(type, 64, out _)
            && (HasEffect(data, type, 10) || HasEffect(data, type, 34))) return WeaponOutputKind.Turret;
        // Launchers only produce supported output with an admitted charge declaring positive damage HP.
        if (markers.Launcher && charge is >= 0 && HasDamage(data, data.Type(charge.Value)))
            return WeaponOutputKind.Missile;
        return WeaponOutputKind.None;
    }

    private static bool HasDamage(StaticData data, in TypeRow type)
    {
        foreach (var attribute in data.TypeAttributes(type))
            if (attribute.AttributeId is 114 or 116 or 117 or 118 && attribute.Value > 0) return true;
        return false;
    }

    private static bool HasEffect(StaticData data, in TypeRow type, int id)
    {
        foreach (var effect in data.TypeEffects(type))
            if (effect.EffectId == id) return true;
        return false;
    }
}
