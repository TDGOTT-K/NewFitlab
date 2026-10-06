using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference.Consumer;

internal static class ApprovedBayReplay
{
    internal static BayCase Case(string id) => id switch
    {
        "natural" => new(id, null, null, false, null),
        "range-upper" => new(id, "1000000000.0", null, false, null),
        "range-over" => new(id, "1000000000.0000001", null, false, null),
        "count-intmax" => new(id, null, "2147483647", false, null),
        "count-intmax-plus-one" => new(id, null, "2147483648", false, null),
        "final-zero" => new(id, null, null, true, null),
        "final-minus-zero" => new(id, null, null, true, "-0.0"),
        "final-negative" => new(id, null, null, true, "-1.0"),
        "count-over-final-negative" => new(id, null, "2147483648", true, "-1.0"),
        _ => throw new InvalidOperationException(id),
    };

    internal static void Run(string id)
    {
        var c = Case(id); var helper = new InstanceFixture(); var files = helper.Original;
        var original = new StaticDataFixture(); var changes = BayCases.Apply(files, c);
        ApprovedBaySources.Verify(original, files, changes, id);
        var input = BayCases.Input(); Assert.Equal(BayCases.InputHash, StaticDataFixture.Hash(input));
        Assert.Equal(input, File.ReadAllBytes(ApprovedBayBundle.CasePath(id, "input.json")));
        EqualSource(original, Path.Combine(ApprovedBayBundle.Root, "observations/cases/original"));
        EqualSource(files, Path.GetDirectoryName(ApprovedBayBundle.CasePath(id, "manifest.json"))!);
        ApprovedBayJson.Bytes(ApprovedBayBundle.CasePath(id, "control.json"),
            ApprovedBaySources.Control(c, files, changes));
        var admitted = files.Compile(); Assert.Null(admitted.Error); Assert.NotNull(admitted.Data);
        var instance = EveFitInstanceAdmission.Compile(input, admitted.Data);
        Assert.Null(instance.Error); Assert.NotNull(instance.Plan);
        ApprovedBayJson.Bytes(ApprovedBayBundle.CasePath(id, "admission.json.gz"), new
        {
            T113Failure = admitted.Error, T114Failure = instance.Error, T113Admitted = true, T114Admitted = true,
            Data = admitted.Data, Plan = instance.Plan,
        });
        ApprovedBayJson.Bytes(ApprovedBayBundle.CasePath(id, "fixture-plan.json.gz"),
            helper.Plan(input, admitted.Data));
        ApprovedBayJson.Bytes(ApprovedBayBundle.CasePath(id, "store-coverage.json.gz"),
            ApprovedBaySources.Coverage(files));
        var scratch = Path.Combine(StaticDataFixture.Root, "artifacts/T174-consumer", id, Guid.NewGuid().ToString("N"));
        var storeDirectory = Path.Combine(scratch, "store");
        var store = helper.Store(storeDirectory);
        var before = Index(storeDirectory);
        var actual = Observe(store, input);
        var expected = ApprovedBayJson.Read(ApprovedBayBundle.CasePath(id, "observed.json"));
        ApprovedBayJson.Equal(expected, actual, id + "/all-public-fields");
        ApprovedBayJson.Bytes(ApprovedBayBundle.CasePath(id, "observed.json"), actual);
        Shape(id, actual);
        var after = Index(storeDirectory);
        ApprovedBayJson.Equal(before, after, "read-only-replay-store");
        ApprovedBayJson.Bytes(ApprovedBayBundle.CasePath(id, "store-before.json"), before);
        ApprovedBayJson.Bytes(ApprovedBayBundle.CasePath(id, "store-after.json"), after);
        var expectedStore = ApprovedBayBundle.CasePath(id, "store");
        Assert.Equal(Names(expectedStore), Names(storeDirectory));
        foreach (var path in Names(expectedStore))
            Assert.Equal(ApprovedBayBundle.Hash(Path.Combine(expectedStore, path)),
                ApprovedBayBundle.Hash(Path.Combine(storeDirectory, path)));
        VerifyArtifactIndex(Path.GetDirectoryName(ApprovedBayBundle.CasePath(id, "artifact-index.json"))!);
        Directory.Delete(scratch, recursive: true); // Only successful disposable replays are removed.
    }

    internal static JsonObject Observe(SdeStore store, byte[] input)
    {
        EveFitAnalysis? analysis = null; EveFitAnalysis? compileAnalysis = null;
        object? analyzeFailure = null; object? compileFailure = null; object? compiled = null;
        var first = new EveFitting(store, useAnalysisCache: false);
        var second = new EveFitting(store, useAnalysisCache: false); Assert.NotSame(first, second);
        try { analysis = first.Analyze(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input))); }
        catch (EngineException error) { analyzeFailure = Failure(error); }
        catch (OverflowException error) { analyzeFailure = Failure(error); }
        EveCompiledFit? fit = null;
        try { fit = second.Compile(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input))); }
        catch (EngineException error) { compileFailure = Failure(error); }
        catch (OverflowException error) { compileFailure = Failure(error); }
        if (fit is not null)
        {
            compileAnalysis = fit.Analysis;
            compiled = new { fit.Source, fit.GraphHash, fit.FitHash, Analysis = compileAnalysis,
                ExportGraph = fit.ExportGraph(), EvaluateBase = fit.EvaluateBase() };
        }
        return ApprovedBayJson.Node(new { Analysis = analysis, AnalyzeFailure = analyzeFailure, Compile = compiled,
            CompileAnalysis = compileAnalysis, CompileFailure = compileFailure,
            PublicAnalyzeExecuted = true, PublicCompileExecuted = true, AnalysisCacheEnabled = false });
    }

    private static object Failure(Exception error)
    {
        var engine = error as EngineException;
        return new { ThrowType = error.GetType().FullName, ThrowMessage = error.Message,
            EngineFailure = engine is null ? null : new { engine.Code, engine.Message, engine.Details, engine.Issues },
            Code = engine?.Code, Message = error.Message, Details = engine?.Details, Issues = engine?.Issues };
    }

    private static void Shape(string id, JsonObject observed)
    {
        if (observed["Analysis"] is null)
        {
            Assert.Null(observed["Compile"]); Assert.Null(observed["CompileAnalysis"]);
            foreach (var name in new[] { "AnalyzeFailure", "CompileFailure" })
            {
                var failure = observed[name]!; var overflow = id == "count-intmax-plus-one";
                Assert.Equal(overflow ? "System.OverflowException" : "NEngine.Core.EngineException",
                    failure["ThrowType"]!.GetValue<string>());
                var message = overflow ? "Arithmetic operation resulted in an overflow."
                    : "Finite bounded native drone control distance required.";
                Assert.Equal(message, failure["ThrowMessage"]!.GetValue<string>());
                Assert.Equal(message, failure["Message"]!.GetValue<string>());
                Assert.Equal(overflow ? null : "EVE_DRONE_CONTROL_RANGE", failure["Code"]?.GetValue<string>());
                Assert.Null(failure["Details"]); Assert.Null(failure["Issues"]);
                if (overflow) Assert.Null(failure["EngineFailure"]);
            }
            return;
        }
        Assert.Null(observed["AnalyzeFailure"]); Assert.Null(observed["CompileFailure"]);
        Assert.Equal(80, observed["Analysis"]!.AsObject().Count);
        ApprovedBayJson.Equal(observed["Analysis"], observed["Compile"]!["Analysis"], "dual-entry-equality");
        ApprovedBayJson.Equal(observed["Analysis"], observed["CompileAnalysis"], "complete-compile-analysis");
        var bits = id switch { "range-upper" => "41cdcd6500000000", "final-zero" => "0000000000000000",
            "final-minus-zero" => "8000000000000000", _ => "40d3880000000000" };
        var bay = observed["Analysis"]!["DroneBay"]!;
        Assert.Equal(bits, bay["ControlRangeMeters"]!.GetValue<string>());
        Assert.Equal(id == "count-intmax" ? int.MaxValue : 0, bay["MaximumActive"]!.GetValue<int>());
    }

    private static void EqualSource(StaticDataFixture files, string directory)
    {
        Assert.Equal(files.ManifestBytes, File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        Assert.Equal(files.Content.Keys.Order(StringComparer.Ordinal), Names(Path.Combine(directory, "files")));
        foreach (var (path, bytes) in files.Content)
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(directory, "files", path)));
    }
    private static string[] Names(string root) => Directory.GetFiles(root, "*", SearchOption.AllDirectories)
        .Select(p => Path.GetRelativePath(root, p).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();
    // The frozen Windows index orders native paths before replacing separators for JSON.
    private static JsonArray Index(string root) => new(Directory.GetFiles(root, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal).Select(p => (JsonNode?)new JsonObject
        { ["Path"] = Path.GetRelativePath(root, p).Replace('\\', '/'), ["Bytes"] = new FileInfo(p).Length,
            ["Sha256"] = ApprovedBayBundle.Hash(p) }).ToArray());
    internal static void VerifyArtifactIndex(string directory)
    {
        var actual = Index(directory); actual.RemoveAt(actual.Select((p, i) => (p, i)).Single(pair =>
            pair.p!["Path"]!.GetValue<string>() == "artifact-index.json").i);
        var run = actual.Select((p, i) => (p, i)).Where(pair =>
            pair.p!["Path"]!.GetValue<string>() == "run.json").ToArray();
        if (run.Length != 0) actual.RemoveAt(Assert.Single(run).i);
        using var file = File.OpenRead(Path.Combine(directory, "artifact-index.json"));
        ApprovedBayJson.Equal(JsonNode.Parse(file), actual, "case-complete-artifact-index");
    }
}
