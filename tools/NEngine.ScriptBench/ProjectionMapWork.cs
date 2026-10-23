using System.Collections;
using System.Reflection;

// Untimed source-derived counts only; does not intercept or instrument production encoding.
internal static class ProjectionMapWork
{
    internal static object Count(object value)
    {
        var maps = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var entries = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Visit(object? item)
        {
            if (item is null || item is string || item.GetType().IsValueType) return;
            if (item is IDictionary dictionary)
            {
                var shape = item switch
                {
                    IReadOnlyDictionary<string, object?> => "object",
                    IReadOnlyDictionary<string, string> => "string",
                    IReadOnlyDictionary<string, double?> => "nullableDouble",
                    _ => "fallback",
                };
                maps[shape] = maps.GetValueOrDefault(shape) + 1;
                entries[shape] = entries.GetValueOrDefault(shape) + dictionary.Count;
                foreach (DictionaryEntry entry in dictionary) Visit(entry.Value);
            }
            else if (item is IEnumerable sequence)
            {
                foreach (var child in sequence) Visit(child);
            }
            else
            {
                foreach (var property in item.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
                    if (property.GetIndexParameters().Length == 0) Visit(property.GetValue(item));
            }
        }
        Visit(value);
        return new { maps, entries };
    }
}
