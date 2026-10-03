using NEngine.Admission.EveStaticData;

namespace NEngine.Host.Static.Files;

internal static class FileInputs
{
    internal static byte[] Read(string path)
    {
        try { return File.ReadAllBytes(path); }
        catch (IOException ex) { throw Io(path, ex); }
        catch (UnauthorizedAccessException ex) { throw Io(path, ex); }
        catch (ArgumentException ex) { throw PathError(path, ex.Message); }
        catch (NotSupportedException ex) { throw PathError(path, ex.Message); }
    }

    internal static IReadOnlyList<EveStaticDataFile> Data(string root, IReadOnlyList<string> paths)
    {
        var fullRoot = Path.TrimEndingDirectorySeparator(Normalize(root));
        CheckNode(fullRoot, true);
        var files = new List<EveStaticDataFile>(paths.Count);
        foreach (var path in paths)
        {
            var segments = path.Split('/');
            if (segments.Any(Alias)) throw PathError(path, "Expected canonical relative slash-separated path.");
            var full = Normalize(Path.Combine(fullRoot, path));
            var prefix = Path.EndsInDirectorySeparator(fullRoot) ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (!full.StartsWith(prefix, comparison)) throw PathError(path, "Path escapes the explicit data root.");
            var node = fullRoot;
            for (var i = 0; i < segments.Length; i++)
            {
                node = Path.Combine(node, segments[i]);
                CheckNode(node, i < segments.Length - 1);
            }
            files.Add(new(path, Read(full)));
        }
        return files;
    }

    private static bool Alias(string segment)
    {
        if (segment.Length == 0 || segment is "." or ".." || segment.EndsWith(' ') || segment.EndsWith('.'))
            return true;
        foreach (var c in segment)
            if (c < 32 || c is ':' or '\\' or '"' or '<' or '>' or '|' or '?' or '*') return true;
        var name = segment.Split('.')[0].ToUpperInvariant();
        return name is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"
            || name.Length == 4 && (name.StartsWith("COM", StringComparison.Ordinal)
                || name.StartsWith("LPT", StringComparison.Ordinal)) && name[3] is >= '1' and <= '9';
    }

    private static string Normalize(string path)
    {
        try { return Path.GetFullPath(path); }
        catch (ArgumentException ex) { throw PathError(path, ex.Message); }
        catch (NotSupportedException ex) { throw PathError(path, ex.Message); }
        catch (IOException ex) { throw PathError(path, ex.Message); }
    }

    private static void CheckNode(string path, bool directory)
    {
        FileAttributes attributes;
        try { attributes = File.GetAttributes(path); }
        catch (IOException ex) { throw Io(path, ex); }
        catch (UnauthorizedAccessException ex) { throw Io(path, ex); }
        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw PathError(path, "Reparse/link nodes are not accepted in the data root or its file paths.");
        if (directory && (attributes & FileAttributes.Directory) == 0)
            throw PathError(path, "Expected data directory.");
    }

    private static FileInputException PathError(string path, string detail)
        => new(FileErrors.Create(3, "File", "Path", path, detail: detail));
    private static FileInputException Io(string path, Exception ex)
        => new(FileErrors.Create(3, "File", "Io", path, detail: ex.Message));
}
