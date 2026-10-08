using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

// Invoke the actual public API from the unchanged frozen assembly; no duration formula here.
var corePath = Path.GetFullPath(args[0]);
var scan = double.Parse(args[1], CultureInfo.InvariantCulture);
var category = int.Parse(args[2], CultureInfo.InvariantCulture);
var values = new Dictionary<string, double>();
if (category == 6 && scan > 0 && scan <= 1e9)
{
    var resolver = new AssemblyDependencyResolver(corePath);
    AssemblyLoadContext.Default.Resolving += (_, name) =>
        resolver.ResolveAssemblyToPath(name) is { } path
            ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
    var core = AssemblyLoadContext.Default.LoadFromAssemblyPath(corePath);
    var duration = core.GetType("NEngine.Core.TargetLocking", throwOnError: true)!
        .GetMethod("Duration", [typeof(double), typeof(double), typeof(double)])!;
    foreach (var radius in new[] { 40, 400 })
    {
        double value;
        try { value = (double)duration.Invoke(null, [scan, (double)radius, 1.0])!; }
        catch (TargetInvocationException error) when (error.InnerException?.GetType().FullName
            == "NEngine.Core.EngineException"
            && (string?)error.InnerException.GetType().GetProperty("Code")!.GetValue(error.InnerException)
                == "TARGET_LOCK_TIME")
        {
            values.Clear();
            break;
        }
        if (!(value >= 0.001 && value <= 1800))
        {
            values.Clear();
            break;
        }
        values[$"lock.time_{radius}m_s"] = value;
    }
}
Console.WriteLine(JsonSerializer.Serialize(values));
