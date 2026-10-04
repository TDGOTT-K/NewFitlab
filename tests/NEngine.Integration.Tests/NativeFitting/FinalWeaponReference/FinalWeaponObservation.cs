using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;

internal static class FinalWeaponObservation
{
    internal static JsonObject Read(WeaponFixture fixture, WeaponCase c, JsonArray changes)
    {
        var input = WeaponCases.Input(c);
        var utf8 = Encoding.UTF8.GetString(input);
        EveFitAnalysis? analysis = null;
        EveCompiledFit? compiled = null;
        object? analyzeFailure = null;
        object? compileFailure = null;
        object? projectionFailure = null;
        object? projection = null;
        try { analysis = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(utf8)); }
        catch (EngineException e) { analyzeFailure = new { e.Code, e.Message, e.Details, e.Issues }; }
        // Fresh engine and freshly parsed original request: never derive compilation from Analyze.
        try { compiled = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Compile(Wire.Parse<EveFitRequest>(utf8)); }
        catch (EngineException e) { compileFailure = new { e.Code, e.Message, e.Details, e.Issues }; }
        if (compiled is not null)
        {
            try { projection = new { compiled.Analysis, compiled.Source, compiled.FitHash, compiled.GraphHash,
                ExportGraph = compiled.ExportGraph(), EvaluateBase = compiled.EvaluateBase() }; }
            catch (EngineException e) { projectionFailure = new { e.Code, e.Message, e.Details, e.Issues }; }
        }
        return JsonSerializer.SerializeToNode(new
        {
            Analysis = analysis, AnalyzeFailure = analyzeFailure, Compile = projection,
            CompileFailure = compileFailure, CompileSucceeded = compiled is not null,
            ProjectionFailure = projectionFailure, PublicAnalyzeExecuted = true, PublicCompileExecuted = true,
            T113Failure = (object?)null, T114Failure = (object?)null, NoPlan = false,
            InputSha256 = StaticDataFixture.Hash(input), fixture.Plan.SubsetSha256,
            fixture.Plan.SourceManifestSha256, fixture.Plan.Binding, Changes = changes,
            Sources = WeaponSources.Read(fixture, Wire.Parse<EveFitRequest>(utf8)),
            FinalSources = FinalWeaponSources.Read(fixture),
        }, CalibrationCapture.Options)!.AsObject();
    }
}
