using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

internal static class MissileSpecializationReference
{
    internal static FrozenQualification Run(MissileSpecializationFixture fixture)
    {
        var core = typeof(EveFitting).Assembly;
        Write(fixture.DirectoryPath, "runtime-identity.json", new
        {
            sourceCommit = StaticDataFixture.Commit,
            rawOracleManifest = Hash(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root, "oracle/raw/ORACLE.json"))),
            runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            argv = Environment.GetCommandLineArgs(), process = Environment.ProcessPath,
            core = Identity(core), assemblies = AppDomain.CurrentDomain.GetAssemblies().Select(Identity).ToArray()
        });
        var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(fixture.Input));
        EveFitAnalysis? analysis = null;
        EveCompiledFit? compiled = null;
        Exception? analyzeFailure = null;
        Exception? compileFailure = null;
        try { analysis = new EveFitting(fixture.Store, useAnalysisCache: false).Analyze(request); }
        catch (Exception error) { analyzeFailure = error; }
        try { compiled = new EveFitting(fixture.Store, useAnalysisCache: false).Compile(request); }
        catch (Exception error) { compileFailure = error; }
        var snapshot = compiled?.ExportGraph();
        var traces = compiled?.EvaluateBase();
        var exported = snapshot?.EvaluateBase(snapshot.Source);
        Write(fixture.DirectoryPath, "public-analysis.json", analysis);
        Write(fixture.DirectoryPath, "public-compile-analysis.json", compiled?.Analysis);
        Write(fixture.DirectoryPath, "public-export-graph.json", snapshot);
        Write(fixture.DirectoryPath, "public-base-traces.json", traces);
        Write(fixture.DirectoryPath, "public-exported-base-traces.json", exported);
        Write(fixture.DirectoryPath, "public-errors.json", new
        {
            Analyze = Failure(analyzeFailure), Compile = Failure(compileFailure),
            publicAnalyzeExecuted = true, publicCompileExecuted = true
        });
        Assert.Null(analyzeFailure);
        Assert.NotNull(analysis);
        if (compiled is not null)
        {
            Assert.Null(compileFailure);
            Assert.Equal(Serialize(analysis), Serialize(compiled.Analysis));
            Assert.Equal(Serialize(traces), Serialize(exported));
        }
        else Assert.IsType<EngineException>(compileFailure);
        return new(analysis, snapshot, traces, (compileFailure as EngineException)?.Code);
    }

    internal static object? Failure(Exception? error)
    {
        if (error is null) return null;
        var engine = error as EngineException;
        return new { type = error.GetType().FullName, error.Message, Code = engine?.Code,
            Details = engine?.Details, Issues = engine?.Issues, fullException = error.ToString() };
    }

    internal static void Write(string directory, string name, object? value)
        => File.WriteAllBytes(Path.Combine(directory, name), Serialize(value));

    internal static byte[] Serialize(object? value, params JsonConverter[] converters)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        options.Converters.Add(new ExactDouble());
        foreach (var converter in converters) options.Converters.Add(converter);
        return JsonSerializer.SerializeToUtf8Bytes(value, options);
    }

    private static object Identity(Assembly assembly)
    {
        var path = assembly.Location;
        var pdb = Path.ChangeExtension(path, ".pdb");
        return new { assembly.FullName, path, mvid = assembly.ManifestModule.ModuleVersionId,
            sha256 = File.Exists(path) ? Hash(File.ReadAllBytes(path)) : null,
            pdb, pdbSha256 = File.Exists(pdb) ? Hash(File.ReadAllBytes(pdb)) : null };
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed class ExactDouble : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(BitConverter.DoubleToUInt64Bits(value).ToString("x16"));
    }
}
