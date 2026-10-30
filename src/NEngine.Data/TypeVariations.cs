using System;
using System.Runtime.InteropServices;

namespace NEngine.Data;

/// <summary>Explicit types metadata, sorted by TypeId. -1 means the source field is absent.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TypeVariationRow(int TypeId, int ParentTypeId, int MetaGroupId);

public sealed partial class StaticData
{
    public ReadOnlySpan<TypeVariationRow> TypeVariations => t.TypeVariations;

    public bool TryGetTypeVariation(int typeId, out TypeVariationRow row)
    {
        int low = 0, high = t.TypeVariations.Length - 1;
        while (low <= high)
        {
            var middle = (low + high) >>> 1;
            var candidate = t.TypeVariations[middle];
            if (candidate.TypeId == typeId) { row = candidate; return true; }
            if (candidate.TypeId < typeId) low = middle + 1; else high = middle - 1;
        }
        row = default;
        return false;
    }
}
