using NEngine.Core.Fitting;
namespace NEngine.Core.Persistence;

/// <summary>All session readers/writers cooperate through the same exclusive file lock.</summary>
public static class FittingStore
{
    public static T Locked<T>(string path, Func<string, T> action)
    {
        var resolved = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(resolved)!);
        using var guard = new FileStream(resolved + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        return action(resolved);
    }
    public static EditSession Create(string path, FittingCatalog catalog, FitBlueprint fit) => Locked(path, p =>
    {
        if (File.Exists(p)) throw new EngineException("OUTPUT_EXISTS", p);
        var session = FittingEditor.Create(catalog, fit); Wire.Write(p, session); return session;
    });
    public static EditResult Execute(string path, long revision, string requestId, string operation, List<EditCommand>? commands)
        => Locked(path, p => {
            var transition = FittingEditor.Execute(Wire.Read<EditSession>(p), revision, requestId, operation, commands);
            if (!transition.Result.Replayed) Wire.Write(p, transition.Session);
            return transition.Result;
        });
}
