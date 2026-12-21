using System;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>External fitting roles shared by request admission and read-only discovery.</summary>
public static class FitInputRoles
{
    public static bool Matches(StaticData data, in TypeRow type, ItemKind kind) => kind switch
    {
        ItemKind.Hull => type.CategoryId is 6 or 65,
        ItemKind.Module => type.CategoryId is 7 or 32 or 66,
        ItemKind.Charge => type.CategoryId == 8,
        ItemKind.Drone => type.CategoryId is 18 or 87,
        ItemKind.Skill => type.CategoryId == 16,
        ItemKind.Implant => type.CategoryId == 20 && !data.TryGetTypeAttribute(type, 1087, out _),
        ItemKind.Booster => type.CategoryId == 20 && data.TryGetTypeAttribute(type, 1087, out _),
        _ => throw new InvalidOperationException($"No external input role for {kind}."),
    };
}
