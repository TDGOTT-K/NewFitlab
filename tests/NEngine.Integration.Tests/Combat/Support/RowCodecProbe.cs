using System.Reflection;
using NEngine.Kernel.Runtime;

namespace NEngine.Integration.Tests.Combat.Support;

/// <summary>
/// Test-only reflection: vary each scalar leaf independently, including double signed zero. A newly added
/// row field is automatically tested; an unsupported representation fails instead of being silently skipped.
/// This detects omitted fields, not arithmetic correctness or canonical field order.
/// </summary>
internal static class RowCodecProbe
{
    internal static string[] MissingLeaves(object codec, Type rowType)
    {
        var contract = typeof(IRowCodec<>).MakeGenericType(rowType);
        if (!contract.IsInstanceOfType(codec)) throw new ArgumentException("Codec does not match row type.");
        var write = contract.GetMethod("Write")!;
        var baseline = Digest(codec, write, Activator.CreateInstance(rowType)!);
        var missing = new List<string>();
        foreach (var path in Leaves(rowType, []))
        {
            foreach (var sample in Samples(path[^1].FieldType))
            {
                var changed = Replace(rowType, path, 0, sample);
                if (Digest(codec, write, changed) == baseline)
                    missing.Add(string.Join(".", path.Select(f => Name(f.Name))) + ":" + sample);
            }
        }
        return missing.ToArray();
    }

    private static string Digest(object codec, MethodInfo write, object row)
    {
        using var writer = new StateWriter();
        write.Invoke(codec, [writer, row]);
        return writer.Finish();
    }

    private static IEnumerable<FieldInfo[]> Leaves(Type type, FieldInfo[] prefix)
    {
        if (type == typeof(bool) || type == typeof(int) || type == typeof(long) || type == typeof(double)
            || type.IsEnum)
        {
            yield return prefix;
            yield break;
        }
        if (!type.IsValueType || type.IsPrimitive)
            throw new InvalidOperationException("Add explicit codec probe samples for " + type);
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (fields.Length == 0) throw new InvalidOperationException("No inspectable row fields: " + type);
        foreach (var field in fields.OrderBy(f => f.Name, StringComparer.Ordinal))
            foreach (var path in Leaves(field.FieldType, [.. prefix, field])) yield return path;
    }

    private static IEnumerable<object> Samples(Type type)
    {
        if (type == typeof(double)) return [1.25d, -0.0d];
        if (type == typeof(bool)) return [true];
        if (type == typeof(int)) return [1, -1];
        if (type == typeof(long)) return [1L, 1L << 40];
        if (type.IsEnum) return [Enum.ToObject(type, 1)];
        throw new InvalidOperationException("No scalar samples for " + type);
    }

    private static object Replace(Type type, FieldInfo[] path, int depth, object value)
    {
        var row = Activator.CreateInstance(type)!;
        var field = path[depth];
        field.SetValue(row, depth == path.Length - 1 ? value : Replace(field.FieldType, path, depth + 1, value));
        return row;
    }

    private static string Name(string name) => name.StartsWith('<') ? name[1..name.IndexOf('>')] : name;
}
