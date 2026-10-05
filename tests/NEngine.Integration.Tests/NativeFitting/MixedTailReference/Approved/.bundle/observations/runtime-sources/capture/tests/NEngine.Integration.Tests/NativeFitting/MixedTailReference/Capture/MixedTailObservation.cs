using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.IO.Compression;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

internal static class MixedTailObservation
{
    internal static JsonObject Observe(WeaponFixture fixture, byte[] input)
    {
        EveFitAnalysis? analysis = null;
        object? analyzeFailure = null;
        object? compiled = null;
        object? compileFailure = null;
        object? projectionFailure = null;
        try
        {
            var engine = new EveFitting(fixture.Store, useAnalysisCache: false);
            analysis = engine.Analyze(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input)));
        }
        catch (EngineException e) { analyzeFailure = new { e.Code, e.Message, e.Details, e.Issues }; }
        try
        {
            var engine = new EveFitting(fixture.Store, useAnalysisCache: false);
            var fit = engine.Compile(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input)));
            try
            {
                compiled = new { fit.Source, fit.GraphHash, fit.FitHash, fit.Analysis,
                    ExportGraph = fit.ExportGraph(), EvaluateBase = fit.EvaluateBase() };
            }
            catch (EngineException e) { projectionFailure = new { e.Code, e.Message, e.Details, e.Issues }; }
        }
        catch (EngineException e) { compileFailure = new { e.Code, e.Message, e.Details, e.Issues }; }
        var parsed = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input));
        return Node(new { Analysis = analysis, AnalyzeFailure = analyzeFailure,
            Compile = compiled, CompileFailure = compileFailure, ProjectionFailure = projectionFailure,
            PublicAnalyzeExecuted = true,
            PublicCompileExecuted = true, NoPlan = false,
            OriginalWeaponSources = WeaponSources.Read(fixture, parsed),
            SelectedSourceInventory = Sources(fixture, parsed, analysis) });
    }

    private static object Sources(WeaponFixture fixture, EveFitRequest request, EveFitAnalysis? analysis)
    {
        return request.Items.Where(i => i.ChargeTypeId.HasValue).Select(item => new
        {
            item.Id, item.TypeId, item.ChargeTypeId, item.Online,
            Module = Pair("module." + item.Id), Charge = Pair("charge." + item.Id),
        }).ToArray();

        // Source inventory is not the evaluator's read trace; failed evaluations have no invented final values.
        object Pair(string id)
        {
            var instance = fixture.Plan.Instances.Single(i => i.Id == id);
            var explicitValues = fixture.Store.ExplicitAttributes(instance.TypeId);
            return new
            {
                Instance = instance,
                Type = fixture.Data.Types.Single(t => t.Record.Id == instance.TypeId),
                Dogma = fixture.Data.TypeDogma.Single(d => d.Record.Id == instance.TypeId),
                Attributes = new[] { 56, 38, 161, 1795, 51, 64, 114, 116, 117, 118, 37, 281, 9, 552 }
                    .Select(attribute =>
                {
                    instance.Attributes.TryGetValue(attribute, out var value);
                    DogmaTrace? trace = null;
                    analysis?.Attributes.TryGetValue(id + "/" + attribute, out trace);
                    var definition = fixture.Plan.Definitions.Single(a => a.Record.Id == attribute);
                    return new { AttributeId = attribute,
                        Definition = definition,
                        RawStoreValue = explicitValues.ContainsKey(attribute) || definition.DefaultValue.HasValue
                            ? fixture.Store.Attribute(instance.TypeId, attribute, allowDeclaredDefault: true) : null,
                        RawDataValue = fixture.Data.Attribute(instance.TypeId, attribute, allowDeclaredDefault: true),
                        ExplicitStore = explicitValues.ContainsKey(attribute),
                        ExplicitInstancePresent = value is not null,
                        ExplicitInstance = value, FinalAnalysisTrace = trace };
                }).ToArray(),
            };
        }
    }

    internal static JsonObject Node(object value)
        => JsonSerializer.SerializeToNode(value, CalibrationCapture.Options)!.AsObject();

    internal static void Write(string directory, string name, object value)
        => File.WriteAllText(Path.Combine(directory, name),
            JsonSerializer.Serialize(value, CalibrationCapture.Options));

    internal static void WriteCompressed(string directory, string name, object value)
    {
        using var file = new FileStream(Path.Combine(directory, name + ".gz"), FileMode.CreateNew);
        using var gzip = new GZipStream(file, CompressionLevel.Fastest);
        JsonSerializer.Serialize(gzip, value, CalibrationCapture.Options);
    }
}
