namespace NEngine.Architecture.Tests;

internal static class Repository
{
    public static string Root
    {
        get
        {
            var path = new DirectoryInfo(AppContext.BaseDirectory);
            while (path is not null && !File.Exists(Path.Combine(path.FullName, "NEngine.slnx"))) path = path.Parent;
            return path?.FullName ?? throw new InvalidOperationException("repository root not found");
        }
    }
}
