using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Native hull declarations, not defaulted capacities or a subsystem-augmented fit.</summary>
public static class FitHullLayout
{
    public static double? Slots(StaticData data, in TypeRow hull, Rack rack)
        => Declared(data, hull, FitSlots.Racks[(int)rack].Attribute);

    public static double? Turrets(StaticData data, in TypeRow hull)
        => Declared(data, hull, FitHardpoints.TurretAttribute);

    public static double? Launchers(StaticData data, in TypeRow hull)
        => Declared(data, hull, FitHardpoints.LauncherAttribute);

    private static double? Declared(StaticData data, in TypeRow hull, int attribute)
        => data.TryGetTypeAttribute(hull, attribute, out var value) ? value : null;
}
