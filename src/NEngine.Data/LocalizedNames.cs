using System;
using System.Runtime.InteropServices;

namespace NEngine.Data;

public enum SdeNameKind : byte { Type, Group, Category, Attribute, Unit, MarketGroup, MetaGroup }
public enum SdeLanguage : byte { En, Zh, Ja, De, Ru, Fr }

/// <summary>Official localized text, sorted by kind, id and language; absent languages have no row.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct LocalizedNameRow(
    SdeNameKind Kind, int Id, SdeLanguage Language, int NameStart, int NameLength);

public sealed partial class StaticData
{
    /// <summary>Verbatim SDE names (displayName for attributes/units), without language fallback.</summary>
    public ReadOnlySpan<LocalizedNameRow> LocalizedNames(SdeNameKind kind, int id)
    {
        var rows = t.LocalizedNames;
        int lo = 0, hi = rows.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) >>> 1;
            var row = rows[mid];
            if (row.Kind < kind || (row.Kind == kind && row.Id < id)) lo = mid + 1;
            else hi = mid;
        }
        var end = lo;
        while (end < rows.Length && rows[end].Kind == kind && rows[end].Id == id) end++;
        return rows.AsSpan(lo, end - lo);
    }
}
