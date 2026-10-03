using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;

var root = Path.GetFullPath(args[0]);
if (args.Length > 1 && args[1] == "--api")
{
    var assembly = System.Reflection.Assembly.LoadFrom(Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll"));
    foreach (var name in new[] { "EveFitting", "EveCompiledFit", "EveFitRequest", "EveFitAnalysis",
        "EveFittingGraphSnapshot" })
    {
        var type = assembly.GetTypes().Single(t => t.Name == name);
        Console.WriteLine(type.FullName);
        foreach (var ctor in type.GetConstructors()) Console.WriteLine("constructor: " + ctor);
        foreach (var property in type.GetProperties().Where(p => name is "EveFitRequest" or "EveFittingGraphSnapshot"
            || p.Name is "Analysis" or "Coverage" or "SemanticBindings"))
            Console.WriteLine("property: " + property);
        foreach (var method in type.GetMethods().Where(m => m.Name is "Compile" or "ExportGraph"))
            Console.WriteLine("method: " + method);
    }
    foreach (var type in assembly.GetTypes().Where(t => t.Name.Contains("Json", StringComparison.Ordinal)))
    {
        foreach (var property in type.GetProperties(System.Reflection.BindingFlags.Static
            | System.Reflection.BindingFlags.Public).Where(p => p.PropertyType == typeof(JsonSerializerOptions)))
            Console.WriteLine("JSON options: " + type.FullName + "." + property.Name);
        foreach (var field in type.GetFields(System.Reflection.BindingFlags.Static
            | System.Reflection.BindingFlags.Public).Where(p => p.FieldType == typeof(JsonSerializerOptions)))
            Console.WriteLine("JSON options field: " + type.FullName + "." + field.Name);
    }
    return;
}
var fixture = Path.Combine(root, "tests/fixtures/eve-static-data");
var manifest = File.ReadAllBytes(Path.Combine(fixture, "manifest.json"));
using var json = JsonDocument.Parse(manifest);
var files = json.RootElement.GetProperty("files").EnumerateArray().Select(f =>
{
    var path = f.GetProperty("path").GetString()!;
    return new EveStaticDataFile(path, File.ReadAllBytes(Path.Combine(fixture, "files", path)));
}).ToArray();
var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(manifest));
var binding = new EveStaticDataBinding("eve-static-data-subset-v1",
    "d45e7547f6daba2a9d94707ac30d85b2e60b59c8", 3503375,
    "ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2", hash);
var admitted = EveStaticDataAdmission.Compile(manifest, files, binding);
if (admitted.Error is not null) throw new InvalidOperationException(admitted.Error.ToString());
var data = admitted.Data!;
var signatures = new SortedDictionary<(int, int), object>();
foreach (var name in new[] { "rifter-example-skills", "caracal-heavy-example-skills" })
{
    var input = File.ReadAllBytes(Path.Combine(root,
        "tests/NEngine.Integration.Tests/Dogma/Fixtures", name + ".request.json"));
    var result = EveFitInstanceAdmission.Compile(input, data);
    if (result.Error is not null) throw new InvalidOperationException(result.Error.ToString());
    var plan = result.Plan!;
    var count = 0;
    for (var n = 0; n < plan.Instances.Count; n++)
    {
        var item = plan.Instances[n];
        var dogma = data.TypeDogma.FirstOrDefault(d => d.Record.Id == item.TypeId);
        Console.WriteLine(JsonSerializer.Serialize(new { fit = name, ordinal = n, item.Id, item.TypeId,
            item.GroupId, item.CategoryId, state = plan.DeclaredStates.FirstOrDefault(s => s.InstanceId == item.Id),
            effects = dogma?.Effects }));
        if (item.TypeId == 0 || dogma is null) continue;
        count += dogma.Effects.Count;
        foreach (var reference in dogma.Effects)
        {
            var effect = data.Effects.Single(e => e.Record.Id == reference.EffectId);
            signatures[(item.TypeId, reference.EffectId)] = new { item.TypeId, item.GroupId, item.CategoryId,
                effect = effect.Record.Raw };
        }
    }
    Console.WriteLine(JsonSerializer.Serialize(new { fit = name, instances = plan.Instances.Count, effects = count,
        data.Binding, data.SubsetSha256, data.SourceManifestSha256 }));
}
foreach (var signature in signatures.Values) Console.WriteLine(JsonSerializer.Serialize(signature));
