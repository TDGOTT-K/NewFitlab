using System;
using System.Runtime.InteropServices;

namespace NEngine.Data;

/// <summary>Official market node. ParentGroupId -1 denotes a root, never a synthetic GUI node.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct MarketGroupRow(int MarketGroupId, int ParentGroupId);

/// <summary>Only explicit SDE type membership; no row means a known type has no market group.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TypeMarketRow(int TypeId, int MarketGroupId);

public sealed partial class StaticData
{
    public ReadOnlySpan<MarketGroupRow> MarketGroups => t.MarketGroups;

    public bool TryGetTypeMarketGroup(int typeId, out int marketGroupId)
    {
        int lo = 0, hi = t.TypeMarkets.Length - 1;
        while (lo <= hi)
        {
            var mid = (lo + hi) >>> 1;
            var row = t.TypeMarkets[mid];
            if (row.TypeId == typeId) { marketGroupId = row.MarketGroupId; return true; }
            if (row.TypeId < typeId) lo = mid + 1; else hi = mid - 1;
        }
        marketGroupId = -1;
        return false;
    }
}
