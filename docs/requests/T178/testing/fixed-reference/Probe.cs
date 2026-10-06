using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Core;
using NEngine.Core.Dogma;

internal static class Probe
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    public static int Main(string[] args)
    {
        AssemblyLoadContext.Default.Resolving += (_, name) => name.Name == "NEngine.Core"
            ? AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1])) : null;
        return Run(args);
    }

    private static int Run(string[] args)
    {
        var cases = new List<object>();
        foreach (var type in new[] { 439, 434 })
        {
            var effect = type == 439 ? 6731 : 6730;
            RecordCompile(cases, args[0], type, effect, "natural", _ => { }, null);
            foreach (var attribute in type == 439 ? new[] { 20, 567, 796, 4, 37 }
                : new[] { 20, 567, 796, 4, 37, 554, 552 })
            {
                RecordCompile(cases, args[0], type, effect, "missing-" + attribute,
                    g => Item(g, attribute).Attributes.Remove(attribute), "EVE_PROPULSION_ATTRIBUTE");
                RecordCompile(cases, args[0], type, effect, "unit-" + attribute,
                    g => g.Definitions[attribute] = g.Definitions[attribute] with { UnitId = -1 },
                    "EVE_PROPULSION_ATTRIBUTE");
                RecordCompile(cases, args[0], type, effect, "definition-" + attribute,
                    g => g.Definitions.Remove(attribute), "EVE_PROPULSION_ATTRIBUTE");
                foreach (var value in new[] { 0d, -1d, double.NaN, double.PositiveInfinity })
                {
                    var expected = value == 0 && attribute is 796 or 554 ? null : "EVE_PROPULSION_ATTRIBUTE";
                    RecordCompile(cases, args[0], type, effect, "value-" + attribute + "-" + Bits(value),
                        g => Item(g, attribute).Attributes[attribute] = new(value, "task-local-negative-control"),
                        expected);
                }
            }
            RecordCompile(cases, args[0], type, effect, "wrong-category",
                g => g.Items[1] = g.Items[1] with { CategoryId = 6 }, "EVE_PROPULSION_UNSUPPORTED");
            RecordCompile(cases, args[0], type, effect, "wrong-group",
                g => g.Items[1] = g.Items[1] with { GroupId = 25 }, "EVE_PROPULSION_UNSUPPORTED");
            RecordCompile(cases, args[0], type, 1851, "wrong-effect", _ => { }, "EVE_PROPULSION_UNSUPPORTED");
        }
        var formulas = new List<object>();
        foreach (var bonus in new[] { 115d, 500d })
            foreach (var mass in new[] { 1067000d, 1567000d })
                RecordFormula(formulas, mass, 1500000, bonus, null);
        foreach (var index in new[] { 0, 1, 2 })
            foreach (var value in new[] { 0d, -1d, double.NaN, double.PositiveInfinity })
            {
                var values = new[] { 1067000d, 1500000d, 115d };
                values[index] = value;
                RecordFormula(formulas, values[0], values[1], values[2],
                    double.IsFinite(value) ? "DOGMA_FORMULA_DOMAIN" : "NON_FINITE");
            }
        var output = new
        {
            Boundary = "standalone public helper on original records; NOT EveFitting or admitted production",
            RuleVersion = EvePropulsion.RuleVersion,
            PublicInterface = typeof(EvePropulsion).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Select(m => m.ToString()).ToArray(),
            Cases = cases, Formulas = formulas,
            Runtime = new
            {
                Framework = RuntimeInformation.FrameworkDescription,
                RuntimeVersion = Environment.Version.ToString(),
                Architecture = RuntimeInformation.ProcessArchitecture.ToString(),
                Process = Environment.ProcessPath,
                Assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic)
                    .OrderBy(a => a.FullName, StringComparer.Ordinal).Select(a => new
                    {
                        Name = a.FullName, a.Location, Mvid = a.ManifestModule.ModuleVersionId,
                        File = Identity(a.Location)
                    }).ToArray(),
                NativeModules = Process.GetCurrentProcess().Modules.Cast<ProcessModule>()
                    .OrderBy(m => m.FileName, StringComparer.Ordinal).Select(m => new
                    {
                        Path = m.FileName, File = Identity(m.FileName)
                    }).ToArray()
            }
        };
        Console.WriteLine(JsonSerializer.Serialize(output, Json));
        return 0;
    }

    private static void RecordCompile(List<object> output, string fixture, int type, int effect, string label,
        Action<DogmaGraph> change, string? expected)
    {
        var graph = Natural(fixture, type);
        change(graph);
        object? edges = null;
        object? failure = null;
        try
        {
            var actual = EvePropulsion.Compile(graph, graph.Items[1], effect);
            if (expected != null) throw new InvalidOperationException("Expected refusal: " + label);
            if (actual.Count != (effect == 6730 ? 3 : 2)) throw new InvalidOperationException("Edge count");
            var mass = actual[0];
            var velocity = actual[1];
            if (mass.SourceAttribute != 796 || mass.TargetAttribute != 4 || mass.Operation != 2
                || mass.PenaltyEligible || mass.PenaltyGroup != "default"
                || velocity.SourceAttribute != 20 || velocity.TargetAttribute != 37 || velocity.Operation != 4
                || !velocity.PenaltyEligible || velocity.PenaltyGroup != "post_multiply"
                || JsonSerializer.Serialize(velocity.Formula) !=
                    JsonSerializer.Serialize(EvePropulsion.FactorFormula("module", "ship")))
                throw new InvalidOperationException("Edge/formula structure");
            if (effect == 6730 && (actual[2].SourceAttribute != 554 || actual[2].TargetAttribute != 552
                || actual[2].Operation != 6 || !actual[2].PenaltyEligible || actual[2].PenaltyGroup != "default"))
                throw new InvalidOperationException("Signature edge");
            foreach (var edge in actual)
                if (edge.SourceId != "module" || edge.TargetId != "ship" || edge.EffectId != effect)
                    throw new InvalidOperationException("Source/target/effect identity");
            edges = actual;
        }
        catch (EngineException error)
        {
            if (error.Code != expected) throw;
            failure = new { Type = error.GetType().FullName, error.Code, error.Message, error.Details };
        }
        output.Add(new
        {
            TypeId = type, EffectId = effect, Label = label, ExpectedCode = expected, Graph = graph,
            InputBits = graph.Items.SelectMany(i => i.Attributes.Select(a => new
                { Item = i.Id, Attribute = a.Key, Bits = Bits(a.Value.Value) })).ToArray(),
            Edges = edges, Exception = failure
        });
    }

    private static void RecordFormula(List<object> output, double mass, double thrust, double bonus,
        string? expected)
    {
        object? result = null;
        object? failure = null;
        try
        {
            var value = EvePropulsion.SpeedMultiplier(mass, thrust, bonus);
            if (expected != null) throw new InvalidOperationException("Expected formula refusal");
            result = new { Value = value, Bits = Bits(value) };
        }
        catch (EngineException error)
        {
            if (error.Code != expected) throw;
            failure = new { Type = error.GetType().FullName, error.Code, error.Message, error.Details };
        }
        output.Add(new { Mass = mass, Thrust = thrust, Bonus = bonus,
            InputBits = new[] { Bits(mass), Bits(thrust), Bits(bonus) }, Result = result, Exception = failure });
    }

    private static DogmaGraph Natural(string fixture, int moduleType)
    {
        var graph = new DogmaGraph();
        foreach (var id in new[] { 4, 20, 37, 552, 554, 567, 796 })
        {
            var raw = Read(fixture, "dogmaAttributes.jsonl", id);
            graph.Definitions[id] = new(id, raw.GetProperty("name").GetString()!,
                raw.GetProperty("unitID").GetInt32(), raw.GetProperty("defaultValue").GetDouble(),
                raw.GetProperty("stackable").GetBoolean());
        }
        foreach (var type in new[] { 587, moduleType })
        {
            var raw = Read(fixture, "types.jsonl", type);
            var group = raw.GetProperty("groupID").GetInt32();
            var category = Read(fixture, "groups.jsonl", group).GetProperty("categoryID").GetInt32();
            if (type == 587 ? group != 25 || category != 6 : group != 46 || category != 7)
                throw new InvalidOperationException("Natural family mismatch");
            var item = new DogmaItem
            {
                Id = type == 587 ? "ship" : "module", TypeId = type, GroupId = group, CategoryId = category,
                OwnerId = "pilot", ShipId = "ship", LocationId = type == 587 ? null : "ship"
            };
            var dogma = Read(fixture, "typeDogma.jsonl", type);
            foreach (var attribute in dogma.GetProperty("dogmaAttributes").EnumerateArray())
            {
                var id = attribute.GetProperty("attributeID").GetInt32();
                if (graph.Definitions.ContainsKey(id)) item.Attributes[id] =
                    new(attribute.GetProperty("value").GetDouble(), "original-typeDogma:" + type);
            }
            if (type == 587) item.Attributes[4] = new(raw.GetProperty("mass").GetDouble(), "original-types.mass");
            else
            {
                var effect = type == 439 ? 6731 : 6730;
                if (!dogma.GetProperty("dogmaEffects").EnumerateArray().Any(e =>
                    e.GetProperty("effectID").GetInt32() == effect && e.GetProperty("isDefault").GetBoolean()))
                    throw new InvalidOperationException("Original default missing");
                var declaration = Read(fixture, "dogmaEffects.jsonl", effect);
                if (declaration.GetProperty("effectCategoryID").GetInt32() != 1
                    || (declaration.TryGetProperty("modifierInfo", out var modifiers)
                        && modifiers.GetArrayLength() != 0))
                    throw new InvalidOperationException("Original declaration mismatch");
            }
            graph.Items.Add(item);
        }
        return graph;
    }

    private static JsonElement Read(string fixture, string file, int key)
    {
        foreach (var line in File.ReadLines(Path.Combine(fixture, file)))
        {
            using var json = JsonDocument.Parse(line);
            if (json.RootElement.GetProperty("_key").GetInt32() == key) return json.RootElement.Clone();
        }
        throw new InvalidOperationException("Original record missing: " + file + "/" + key);
    }

    private static DogmaItem Item(DogmaGraph graph, int attribute) =>
        graph.Items[attribute is 4 or 37 or 552 ? 0 : 1];
    private static string Bits(double value) => BitConverter.DoubleToUInt64Bits(value).ToString("x16");
    private static object Identity(string path)
    {
        var version = FileVersionInfo.GetVersionInfo(path);
        using var file = File.OpenRead(path);
        return new { Bytes = file.Length, Sha256 = Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant(),
            version.FileVersion, version.ProductVersion };
    }
}
