using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

internal static class PublicPersonalMicroJump
{
    public static int Main(string[] args)
    {
        AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[3]));
        return Observe(args);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Observe(string[] args)
    {
        var store = new SdeStore(args[0]);
        var bytesWritten = 0;
        foreach (var type in new[] { 4383, 33915 })
        {
            var path = Path.Combine(args[1], "experiments", "ship-mjd-inputs", type + "-level5.request.json");
            var original = File.ReadAllBytes(path);
            using var document = JsonDocument.Parse(original);
            var input = document.RootElement.GetProperty("participants")[0].GetProperty("fit").GetRawText();
            object? observedAnalysis = null;
            try
            {
                var analysis = new EveFitting(store, useAnalysisCache: false)
                    .Analyze(Wire.Parse<EveFitRequest>(input));
                observedAnalysis = new { errors = analysis.Errors, warnings = analysis.Warnings,
                    coverage = analysis.Coverage, analysis.StaticCoverageComplete };
                var compiled = new EveFitting(store, useAnalysisCache: false)
                    .Compile(Wire.Parse<EveFitRequest>(input));
                var graph = compiled.ExportGraph();
                var evaluated = compiled.EvaluateBase();
                var exported = graph.EvaluateBase(graph.Source);
                var roots = graph.EvaluationKeys.Select(key => new { key,
                    compiled = Bits(evaluated[key].Value), exported = Bits(exported[key].Value) }).ToArray();
                var coverage = analysis.Coverage.Single(c => c.SourceId == "module.mjd" && c.EffectId == 4921);
                var edges = graph.Graph.Modifiers.Where(m => m.SourceId == "module.mjd" && m.EffectId == 4921)
                    .ToArray();
                var edge = edges.Single();
                var passed = analysis.Errors.Count == 0 && analysis.StaticCoverageComplete
                    && coverage.Status == "applied_static" && coverage.MatchedTargets == 1
                    && edge.Id == "module.mjd.4921.signature" && edge.SourceAttribute == 973
                    && edge.TargetId == "ship" && edge.TargetAttribute == 552 && edge.Operation == 6
                    && !edge.PenaltyEligible && edge.PenaltyGroup == "default" && edge.Formula is null
                    && roots.All(r => r.compiled == r.exported);
                Write(type, new { type, passed, originalPath = path, originalSha256 = Hash(original),
                    fitSha256 = Hash(System.Text.Encoding.UTF8.GetBytes(input)), observedAnalysis,
                    actualCore = typeof(EveFitting).Assembly.Location,
                    coreMvid = typeof(EveFitting).Module.ModuleVersionId,
                    modifiers = graph.Graph.Modifiers, roots });
                Console.WriteLine(JsonSerializer.Serialize(new { type, passed, roots = roots.Length }));
                if (!passed) return 1;
            }
            catch (Exception error)
            {
                Write(type, new { type, passed = false, originalPath = path, originalSha256 = Hash(original),
                    observedAnalysis, error = error.ToString(), code = (error as EngineException)?.Code,
                    details = (error as EngineException)?.Details });
                Console.WriteLine(error);
                return 1;
            }
        }
        return 0;

        void Write(int type, object result)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(result, new JsonSerializerOptions { WriteIndented = true });
            if (bytesWritten + bytes.Length > 640 * 1024)
                throw new InvalidOperationException("T200 observer output exceeds its 640KiB result budget.");
            File.WriteAllBytes(Path.Combine(args[2], type + ".result.json"), bytes);
            bytesWritten += bytes.Length;
        }
    }

    private static string Bits(double value) => BitConverter.DoubleToUInt64Bits(value).ToString("x16");
    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
}
