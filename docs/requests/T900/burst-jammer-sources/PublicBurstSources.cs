using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

internal static class PublicBurstSources
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static int Main(string[] args)
    {
        AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[3]));
        return Observe(args);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Observe(string[] args)
    {
        var store = new SdeStore(args[0]);
        var original = File.ReadAllBytes(args[1]);
        foreach (var (type, effect) in new[] { (580, 6714), (2117, 6714), (5361, 6714), (5363, 6714), (5365, 6714),
            (20581, 6714), (40690, 6714), (40691, 6714), (40692, 6714), (40693, 6714), (40694, 6714) })
        {
            var request = JsonNode.Parse(original)!.AsObject();
            request["shipTypeId"] = 638;
            request["items"] = new JsonArray(new JsonObject
                { ["id"] = "burst", ["typeId"] = type, ["online"] = true,
                    ["active"] = true, ["slotIndex"] = 0 });
            var seen = new HashSet<int>();
            void Require(int id)
            {
                if (!seen.Add(id)) return;
                var values = store.Read("typeDogma", id).GetProperty("dogmaAttributes").EnumerateArray()
                    .ToDictionary(a => a.GetProperty("attributeID").GetInt32(),
                        a => a.GetProperty("value").GetDouble());
                foreach (var (attribute, minimum) in new[] { (182, 277), (183, 278), (184, 279),
                    (1285, 1286), (1289, 1287), (1290, 1288) })
                    if (values.TryGetValue(attribute, out var skill) && skill != 0)
                    {
                        var skills = request["skills"]!.AsObject();
                        skills[((int)skill).ToString()] = Math.Max(
                            skills[((int)skill).ToString()]?.GetValue<int>() ?? 0, (int)values[minimum]);
                        Require((int)skill);
                    }
            }
            Require(type);
            Require(638);
            var input = Encoding.UTF8.GetBytes(request.ToJsonString());
            File.WriteAllBytes(Path.Combine(args[2], type + ".request.json"), input);
            try
            {
                var analysis = new EveFitting(store, useAnalysisCache: false)
                    .Analyze(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input)));
                var compiled = new EveFitting(store, useAnalysisCache: false)
                    .Compile(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input)));
                var graph = compiled.ExportGraph();
                var evaluated = compiled.EvaluateBase();
                var exported = graph.EvaluateBase(graph.Source);
                var roots = graph.EvaluationKeys.Select(key => new { key,
                    compiled = Bits(evaluated[key].Value), exported = Bits(exported[key].Value) }).ToArray();
                var coverage = analysis.Coverage.Single(c => c.SourceId == "module.burst"
                    && c.EffectId == effect);
                var edges = graph.Graph.Modifiers.Where(m => m.SourceId == "module.burst" && m.EffectId == effect)
                    .ToArray();
                var passed = analysis.Errors.Count == 0 && analysis.StaticCoverageComplete
                    && coverage.Status == "outside_static_projection" && edges.Length == 0
                    && roots.All(r => r.compiled == r.exported);
                Write(type, new { type, effect, passed, inputSha256 = Hash(input),
                    actualCore = typeof(EveFitting).Assembly.Location,
                    coreMvid = typeof(EveFitting).Module.ModuleVersionId,
                    errors = analysis.Errors, warnings = analysis.Warnings, coverage = analysis.Coverage,
                    modifiers = graph.Graph.Modifiers, roots });
                Console.WriteLine(JsonSerializer.Serialize(new { type, effect, passed, roots = roots.Length }));
                if (!passed) return 1;
            }
            catch (Exception error)
            {
                Write(type, new { type, effect, passed = false, error = error.ToString(),
                    code = (error as EngineException)?.Code, details = (error as EngineException)?.Details });
                Console.WriteLine(error);
                return 1;
            }
            void Write(int id, object result) => File.WriteAllBytes(Path.Combine(args[2], id + ".result.json"),
                JsonSerializer.SerializeToUtf8Bytes(result, Options));
        }
        return 0;
    }

    private static string Bits(double value) => BitConverter.DoubleToUInt64Bits(value).ToString("x16");
    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
}
