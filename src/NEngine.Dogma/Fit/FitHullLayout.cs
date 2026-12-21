using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Physical totals used by admission, including accepted subsystem bonuses and SDE defaults.
/// The resolved slot array is complete before admission begins and is never modified afterwards.</summary>
internal readonly struct FitLayout(int[] slots, double turret, double launcher)
{
    internal int this[Rack rack] => slots[(int)rack];
    internal double Turret { get; } = turret;
    internal double Launcher { get; } = launcher;
}

/// <summary>Native declarations, shared with physical admission; absent values are not SDE defaults.</summary>
public static class FitHullLayout
{
    internal const int TurretAttribute = 102, LauncherAttribute = 101;

    /// <summary>Use admission's rack/attribute mapping without summing fitted subsystem bonuses.</summary>
    public static double? Slot(StaticData data, in TypeRow hull, Rack rack)
        => Declared(data, hull, FitSlots.Racks[(int)rack].Attribute);

    /// <summary>Explicit native turret count, including declared zero. Absence remains null.</summary>
    public static double? Turret(StaticData data, in TypeRow hull) => Declared(data, hull, TurretAttribute);

    /// <summary>Explicit native launcher count, independent of turret capacity or available high slots.</summary>
    public static double? Launcher(StaticData data, in TypeRow hull) => Declared(data, hull, LauncherAttribute);

    internal static double? Declared(StaticData data, in TypeRow type, int attribute)
        => data.TryGetTypeAttribute(type, attribute, out var value) ? value : null;
}
