using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

internal static class PublicFamily
{
    private static readonly int[] Types = [24241, 33699, 3441, 23594, 12484, 12485, 12486, 12487, 60515];
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static int Main(string[] args)
    {
        var store = new SdeStore(args[0]);
        var original = File.ReadAllBytes(args[1]);
        var output = args[2];
        foreach (var type in Types)
        {
            var request = JsonNode.Parse(original)!.AsObject();
            var trained = new HashSet<int>();
            void Train(int id, int level)
            {
                var skills = request["skills"]!.AsObject();
                skills[id.ToString()] = Math.Max(skills[id.ToString()]?.GetValue<int>() ?? 0, level);
                if (!trained.Add(id)) return;
                var values = store.Read("typeDogma", id).GetProperty("dogmaAttributes").EnumerateArray()
                    .ToDictionary(a => a.GetProperty("attributeID").GetInt32(), a => a.GetProperty("value").GetDouble());
                foreach (var (attribute, minimum) in new[] { (182, 277), (183, 278), (184, 279),
                    (1285, 1286), (1289, 1287), (1290, 1288) })
                    if (values.TryGetValue(attribute, out var required) && required != 0)
                        Train((int)required, (int)values[minimum]);
            }
            Train(type, 5);
            var input = Encoding.UTF8.GetBytes(request.ToJsonString());
            File.WriteAllBytes(Path.Combine(output, type + ".request.json"), input);
            EveFitAnalysis? analysis = null;
            EveCompiledFit? compiled = null;
            object? analyzeError = null, compileError = null, evaluationError = null;
            try { analysis = new EveFitting(store, useAnalysisCache: false)
                .Analyze(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input))); }
            catch (Exception error) { analyzeError = Failure(error); }
            try { compiled = new EveFitting(store, useAnalysisCache: false)
                .Compile(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input))); }
            catch (Exception error) { compileError = Failure(error); }
            object[]? roots = null;
            object? source = null;
            var edges = -1;
            var equal = false;
            try
            {
                if (compiled is not null)
                {
                    var graph = compiled.ExportGraph();
                    var values = compiled.EvaluateBase();
                    var exported = graph.EvaluateBase(graph.Source);
                    roots = graph.EvaluationKeys.Select(key => (object)new
                        { key, compiled = Bits(values[key].Value), exported = Bits(exported[key].Value) }).ToArray();
                    equal = graph.EvaluationKeys.All(key => Bits(values[key].Value) == Bits(exported[key].Value));
                    edges = graph.Graph.Modifiers.Count(e => e.EffectId == 1730);
                    var key = "skill." + type + "/292";
                    source = new { key, bits = Bits(values[key].Value), trace = values[key],
                        scalingEdges = graph.Graph.Modifiers.Where(e => e.SourceId == "skill." + type
                            && e.EffectId == 146).ToArray() };
                }
            }
            catch (Exception error) { evaluationError = Failure(error); }
            var coverage = analysis?.Coverage.Where(c => c.EffectId == 1730).ToArray();
            var passed = analyzeError is null && compileError is null && evaluationError is null
                && analysis is { StaticCoverageComplete: true } && analysis.Errors.Count == 0
                && compiled is not null && edges == 0 && equal && coverage is { Length: > 0 }
                && coverage.All(c => c.Status == "resolved_no_targets" && c.MatchedTargets == 0);
            var result = new { type, inputSha256 = Convert.ToHexStringLower(SHA256.HashData(input)),
                actualCore = typeof(EveFitting).Assembly.Location, mvid = typeof(EveFitting).Module.ModuleVersionId,
                analyzeError, compileError, evaluationError, analysisErrors = analysis?.Errors,
                warnings = analysis?.Warnings, coverage = analysis?.Coverage, edges, equal, source, roots, passed };
            File.WriteAllBytes(Path.Combine(output, type + ".result.json"),
                JsonSerializer.SerializeToUtf8Bytes(result, Options));
            Console.WriteLine(JsonSerializer.Serialize(new { type, passed, edges, equal, roots = roots?.Length }));
            if (!passed) return 1;
        }
        return 0;
    }

    private static string Bits(double value) => BitConverter.DoubleToUInt64Bits(value).ToString("x16");
    private static object Failure(Exception error) => new
        { type = error.GetType().FullName, code = (error as EngineException)?.Code, error.Message,
            details = (error as EngineException)?.Details, complete = error.ToString() };
}
