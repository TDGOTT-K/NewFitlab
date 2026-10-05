using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

public static class MissileFlightCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        WeaponCapture.Write(output, "identity.json", MissileFlightIdentity.Read());
        var original = new StaticDataFixture();
        File.WriteAllBytes(Path.Combine(output, "original-manifest.json"), original.ManifestBytes);
        SaveFiles(Path.Combine(output, "original-files"), original);
        foreach (var c in MissileFlightCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var changes = new JsonArray();
            var files = MissileFlightCases.Files(c, changes);
            var input = MissileFlightCases.Input();
            var data = files.Compile();
            var instance = data.Data is null ? null : EveFitInstanceAdmission.Compile(input, data.Data);
            File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            SaveFiles(Path.Combine(directory, "files"), files);
            WeaponCapture.Write(directory, "admission.json", new
            {
                T113Failure = data.Error, T114Failure = instance?.Error,
                T113Admitted = data.Data is not null, T114Admitted = instance?.Plan is not null,
                NoPlan = instance?.Plan is null, Data = data.Data, Plan = instance?.Plan, Changes = changes,
            });
            if (instance?.Plan is null)
            {
                WeaponCapture.Write(directory, "observed.json", new
                {
                    Analysis = (object?)null, Compile = (object?)null, T113Failure = data.Error,
                    T114Failure = instance?.Error, PublicAnalyzeExecuted = false, PublicCompileExecuted = false,
                });
                throw new InvalidOperationException(c.Id + ": no admitted target Plan; old entry points stopped.");
            }
            using var fixture = new WeaponFixture(files, input);
            WeaponCapture.Write(directory, "fixture-plan.json", fixture.Plan);
            WeaponStore.Save(directory, fixture.DirectoryPath, files);
            var observed = Observe(fixture, changes);
            WeaponCapture.Write(directory, "observed.json", observed);
            Console.WriteLine(c.Id + ": Analyze=" + observed["AnalyzeFailure"]?.ToJsonString()
                + "; Compile=" + observed["CompileFailure"]?.ToJsonString()
                + "; Projection=" + observed["ProjectionFailure"]?.ToJsonString());
        }
        HullCapture.CheckOriginals();
        WeaponCapture.Write(output, "receipt.json", new
        { Cases = MissileFlightCases.All.Select(c => c.Id), Identity = MissileFlightIdentity.Read(),
            RawCore = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll"),
            LoadedCore = typeof(EveFitting).Assembly.Location,
            CaptureAssembly = typeof(MissileFlightCapture).Assembly.Location,
            ProbeAssembly = Path.Combine(StaticDataFixture.Root, "docs/requests/T159/bin/Release/net10.0/Probe.dll"),
            OriginalsUnchanged = true });
    }

    internal static JsonObject Observe(WeaponFixture fixture, JsonArray changes)
    {
        var utf8 = Encoding.UTF8.GetString(MissileFlightCases.Input());
        EveFitAnalysis? analysis = null;
        EveCompiledFit? compiled = null;
        EveFittingGraphSnapshot? snapshot = null;
        object? analyzeFailure = null;
        object? compileFailure = null;
        object? projectionFailure = null;
        object? projection = null;
        try { analysis = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(utf8)); }
        catch (EngineException e) { analyzeFailure = Failure(e); }
        try { compiled = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Compile(Wire.Parse<EveFitRequest>(utf8)); }
        catch (EngineException e) { compileFailure = Failure(e); }
        if (compiled is not null)
        {
            try
            {
                snapshot = compiled.ExportGraph();
                projection = new { compiled.Analysis, compiled.Source, compiled.FitHash, compiled.GraphHash,
                    ExportGraph = snapshot, EvaluateBase = compiled.EvaluateBase() };
            }
            catch (EngineException e) { projectionFailure = Failure(e); }
        }
        return JsonSerializer.SerializeToNode(new
        {
            Analysis = analysis, AnalyzeFailure = analyzeFailure, Compile = projection,
            CompileFailure = compileFailure, ProjectionFailure = projectionFailure,
            CompileSucceeded = compiled is not null, ProjectionsCompleted = projection is not null,
            T113Failure = (object?)null, T114Failure = (object?)null,
            PublicAnalyzeExecuted = true, PublicCompileExecuted = true, NoPlan = false,
            fixture.Plan.InputSha256, fixture.Plan.SubsetSha256, fixture.Plan.SourceManifestSha256,
            fixture.Plan.Binding, Changes = changes,
            Sources = MissileFlightSources.Read(fixture, analysis, snapshot),
        }, CalibrationCapture.Options)!.AsObject();
    }

    private static object Failure(EngineException e) => new { e.Code, e.Message, e.Details, e.Issues };

    private static void SaveFiles(string directory, StaticDataFixture files)
    {
        Directory.CreateDirectory(directory);
        foreach (var (path, bytes) in files.Content)
        {
            var target = Path.Combine(directory, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
        }
    }
}
