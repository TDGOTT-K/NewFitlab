using System.Text;

namespace NEngine.Host.Fitting;

/// <summary>
/// cn -> tw port of the GUI's content-locked opencc-js converter. See OpenCc/README.md for provenance.
/// Dictionary group precedence, segmentation and IDS skipping intentionally follow that source.
/// </summary>
internal sealed class OpenCcConverter
{
    internal static readonly OpenCcConverter Traditional = new();
    private readonly Trie normalization = new("s");
    private readonly Trie segmentation = new("c", "h");
    private readonly Trie simplified = new("c", "h", "p");
    private readonly Trie taiwan = new("N", "L");

    internal string Convert(string value)
    {
        var normalized = normalization.Convert(value);
        var result = new StringBuilder(normalized.Length);
        foreach (var segment in segmentation.Segment(normalized))
            result.Append(taiwan.Convert(simplified.Convert(segment)));
        return result.ToString();
    }

    internal static string DictionaryText(string key)
    {
        using var stream = typeof(OpenCcConverter).Assembly.GetManifestResourceStream(
            $"NEngine.Host.Fitting.OpenCc.{key}.txt")!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private sealed class Node
    {
        internal readonly Dictionary<int, Node> Children = [];
        internal string? Replacement;
    }

    private sealed class Trie
    {
        private readonly Node root = new();

        internal Trie(params string[] dictionaries)
        {
            // loadDictGroup reverses groups: the first dictionary wins duplicate keys.
            for (var i = dictionaries.Length - 1; i >= 0; i--)
            {
                using var reader = new StringReader(DictionaryText(dictionaries[i]));
                while (reader.ReadLine() is { } line)
                {
                    var entry = line.Split(' ');
                    var node = root;
                    for (var at = 0; at < entry[0].Length; at += ScalarLength(entry[0], at))
                    {
                        var scalar = Scalar(entry[0], at);
                        if (!node.Children.TryGetValue(scalar, out var child))
                            node.Children.Add(scalar, child = new());
                        node = child;
                    }
                    node.Replacement = entry[1];
                }
            }
        }

        private (int End, string? Replacement) Match(string value, int start)
        {
            var node = root;
            (int End, string? Replacement) longest = (0, null);
            for (var at = start; at < value.Length;)
            {
                if (!node.Children.TryGetValue(Scalar(value, at), out var child)) break;
                at += ScalarLength(value, at);
                node = child;
                if (node.Replacement is not null) longest = (at, node.Replacement);
            }
            return longest;
        }

        internal string Convert(string value)
        {
            var result = new StringBuilder(value.Length);
            for (var at = 0; at < value.Length;)
            {
                var match = Match(value, at);
                if (match.End > 0)
                {
                    result.Append(match.Replacement);
                    at = match.End;
                }
                else
                {
                    var end = UnmatchedEnd(value, at);
                    result.Append(value, at, end - at);
                    at = end;
                }
            }
            return result.ToString();
        }

        internal IEnumerable<string> Segment(string value)
        {
            var unmatched = -1;
            for (var at = 0; at < value.Length;)
            {
                var match = Match(value, at);
                if (match.End > 0)
                {
                    if (unmatched >= 0) yield return value[unmatched..at];
                    unmatched = -1;
                    yield return value[at..match.End];
                    at = match.End;
                }
                else
                {
                    if (unmatched < 0) unmatched = at;
                    at = UnmatchedEnd(value, at);
                }
            }
            if (unmatched >= 0) yield return value[unmatched..];
        }
    }

    private static int ScalarLength(string value, int at) => char.IsSurrogatePair(value, at) ? 2 : 1;
    private static int Scalar(string value, int at)
        => ScalarLength(value, at) == 2 ? char.ConvertToUtf32(value, at) : value[at];

    private static int UnmatchedEnd(string value, int at)
    {
        var end = IdeographicSequenceEnd(value, at);
        return end > at ? end : at + ScalarLength(value, at);
    }

    private static int IdeographicSequenceEnd(string value, int at)
    {
        var scalar = Scalar(value, at);
        var count = scalar is >= 12272 and <= 12273 ? 2 : scalar is >= 12274 and <= 12275 ? 3
            : scalar is >= 12276 and <= 12287 ? 2 : 0;
        if (count == 0) return 0;
        var end = at + ScalarLength(value, at);
        for (var i = 0; i < count; i++)
        {
            if (end >= value.Length) return 0;
            var nested = IdeographicSequenceEnd(value, end);
            end = nested > 0 ? nested : end + ScalarLength(value, end);
        }
        return end;
    }
}
