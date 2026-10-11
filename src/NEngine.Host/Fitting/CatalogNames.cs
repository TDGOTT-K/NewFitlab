using System.Collections.ObjectModel;
using NEngine.Data;

namespace NEngine.Host.Fitting;

/// <summary>Share immutable language maps between summaries referencing the same SDE record.</summary>
internal sealed class CatalogNames(StaticData data)
{
    private readonly Dictionary<(SdeNameKind, int), IReadOnlyDictionary<string, string>> cache = [];

    public IReadOnlyDictionary<string, string> Get(SdeNameKind kind, int id)
    {
        if (cache.TryGetValue((kind, id), out var names)) return names;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in data.LocalizedNames(kind, id))
            values.Add(row.Language.ToString().ToLowerInvariant(), data.Name(row.NameStart, row.NameLength));
        names = new ReadOnlyDictionary<string, string>(values);
        cache.Add((kind, id), names);
        return names;
    }
}
