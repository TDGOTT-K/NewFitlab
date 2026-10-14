using System.IO;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host;

/// <summary>
/// Typed entry point for static fitting. A session retains one complete static library across evaluations;
/// each input is compiled and evaluated by Dogma without caching previous fits.
/// </summary>
public sealed class FittingSession
{
    /// <summary>Reuse an already loaded library, including when several sessions share the same data.</summary>
    public FittingSession(StaticData data)
    {
        Data = data;
    }

    /// <summary>The library used by every evaluation and its compiled explanation sources.</summary>
    public StaticData Data { get; }

    /// <summary>
    /// Load the requested SDE build using the Data boundary's default path and environment override.
    /// The selected library must match the requested build before a session can evaluate any fits.
    /// Importing the pinned SDE remains the responsibility of <c>ne data</c>.
    /// </summary>
    /// <param name="build">The SDE build identity required by the caller's ruleset.</param>
    /// <param name="repositoryRoot">Root containing <c>.cache/static/current.bin</c>.</param>
    /// <returns>A session bound to the requested build.</returns>
    /// <exception cref="InvalidDataException">The selected library belongs to a different SDE build.</exception>
    public static FittingSession LoadStatic(int build, string repositoryRoot)
    {
        var data = StaticData.LoadDefault(repositoryRoot);
        if (data.Build != build)
        {
            var configured = Environment.GetEnvironmentVariable(StaticData.PathVariable);
            var path = Path.GetFullPath(configured ?? Path.Combine(repositoryRoot, ".cache", "static", "current.bin"));
            var source = configured is null ? "repo default" : StaticData.PathVariable;
            var entryPoint = Path.Combine(Path.GetFullPath(repositoryRoot), "ne.ps1").Replace("'", "''");
            throw new InvalidDataException(
                $"Requested SDE build {build}, but loaded build {data.Build}. " +
                $"Loaded file '{path}' (source: {source}). " +
                $"Re-run import: $env:{StaticData.PathVariable}=$null; & '{entryPoint}' data");
        }
        return new FittingSession(data);
    }

    /// <summary>Compile and evaluate a typed fit, returning Dogma's attributes, stats and issues.</summary>
    /// <param name="input">The complete fit, including module states, charges and skill levels.</param>
    /// <returns>The existing Dogma result; warnings retain Dogma's normal evaluation behavior.</returns>
    public FitResult EvaluateFit(FitInput input)
        => EvaluateFit(input, out _);

    /// <summary>
    /// Evaluate once and retain the same compilation for explanations. Its items, edges, slots and program
    /// provide the existing source identities, effects, operations and stacking information.
    /// </summary>
    /// <param name="input">The complete typed fit to evaluate.</param>
    /// <param name="compiled">The compilation used for the returned result, referencing this session's data.</param>
    /// <returns>Dogma's result from the supplied compilation, without a separate explanation calculation.</returns>
    public FitResult EvaluateFit(FitInput input, out CompiledFit compiled)
    {
        compiled = FitCompiler.Compile(Data, input);
        return compiled.Evaluate();
    }
}
