using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

public static class WeaponCapture
{
    internal static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    internal static void Write(string directory, string name, object value)
        => File.WriteAllText(Path.Combine(directory, name),
            JsonSerializer.Serialize(value, CalibrationCapture.Options));

    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        Write(output, "identity.json", Identity());
        var original = new StaticDataFixture();
        File.WriteAllBytes(Path.Combine(output, "original-manifest.json"), original.ManifestBytes);
        SaveFiles(Path.Combine(output, "original-files"), original);
        foreach (var c in WeaponCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var changes = new JsonArray();
            var files = WeaponCases.Files(c, changes);
            var input = WeaponCases.Input(c);
            var data = files.Compile();
            var instance = data.Data is null ? null : EveFitInstanceAdmission.Compile(input, data.Data);
            File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            SaveFiles(Path.Combine(directory, "files"), files);
            Write(directory, "admission.json", new { T113Failure = data.Error, T114Failure = instance?.Error,
                T113Admitted = data.Data is not null, T114Admitted = instance?.Plan is not null,
                NoPlan = instance?.Plan is null, Data = data.Data, Plan = instance?.Plan });
            if (instance?.Plan is null)
            {
                Write(directory, "observed.json", new { Analysis = (object?)null, Baseline = (object?)null,
                    T113Failure = data.Error, T114Failure = instance?.Error,
                    PublicAnalyzeExecuted = false, BaselineExecuted = false });
                Console.WriteLine(c.Id + ": admission rejected");
                continue;
            }
            using var fixture = new WeaponFixture(files, input);
            Write(directory, "fixture-plan.json", fixture.Plan);
            WeaponStore.Save(directory, fixture.DirectoryPath, files);
            var observed = Observe(fixture, c, changes);
            Write(directory, "observed.json", observed);
            Console.WriteLine(c.Id + ": Analyze=" + observed["AnalyzeFailure"]?.ToJsonString()
                + "; Baseline=" + observed["BaselineFailure"]?.ToJsonString());
        }
        HullCapture.CheckOriginals();
        Write(output, "receipt.json", new { Cases = WeaponCases.All.Select(c => c.Id),
            Identity = Identity(), RawCore = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll"),
            LoadedCore = typeof(EveFitting).Assembly.Location,
            FixtureAssembly = typeof(WeaponCapture).Assembly.Location,
            FixtureAssemblySha256 = Hash(typeof(WeaponCapture).Assembly.Location), OriginalsUnchanged = true });
    }

    internal static JsonObject Observe(WeaponFixture fixture, WeaponCase c, JsonArray changes)
    {
        var input = WeaponCases.Input(c);
        var parsed = Wire.Parse<EveFitRequest>(System.Text.Encoding.UTF8.GetString(input));
        var first = parsed.Items.First(i => i.ChargeTypeId.HasValue);
        Assert.Equal(c.Caracal ? 501 : 484, first.TypeId);
        Assert.Equal(c.Caracal ? 209 : 178, first.ChargeTypeId);
        EveFitAnalysis? analysis = null;
        EveWeaponBaseResult? baseline = null;
        object? analyzeFailure = null;
        object? baselineFailure = null;
        try { analysis = new EveFitting(fixture.Store, useAnalysisCache: false).Analyze(parsed); }
        catch (EngineException e) { analyzeFailure = new { e.Code, e.Message, e.Details, e.Issues }; }
        try { baseline = EveWeaponBaseline.Analyze(fixture.Store, first.TypeId, first.ChargeTypeId!.Value); }
        catch (EngineException e) { baselineFailure = new { e.Code, e.Message, e.Details, e.Issues }; }
        return JsonSerializer.SerializeToNode(new
        {
            Analysis = analysis, AnalyzeFailure = analyzeFailure,
            Baseline = baseline, BaselineFailure = baselineFailure,
            T113Failure = (object?)null, T114Failure = (object?)null,
            PublicAnalyzeExecuted = true, BaselineExecuted = true, NoPlan = false,
            InputSha256 = StaticDataFixture.Hash(input), fixture.Plan.SubsetSha256,
            fixture.Plan.SourceManifestSha256, fixture.Plan.Binding, Changes = changes,
            Sources = WeaponSources.Read(fixture, parsed),
        }, CalibrationCapture.Options)!.AsObject();
    }

    internal static object Identity()
    {
        var root = StaticDataFixture.Root;
        var raw = Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(Hash(raw), Hash(loaded));
        var windows = new Dictionary<string, string>
        {
            ["Data/EveWeaponBaseline.cs"] = "1-81", ["Data/Sde.cs"] = "1-125,263-299",
            ["Dogma/EveFitting.cs"] = "172-178,236-264,313-377,866-876",
            ["Attributes.cs"] = "1-12", ["Fitting/Contracts.cs"] = "63-72",
            ["Serialization.cs"] = "1-34",
        };
        return new
        {
            FrozenCommit = StaticDataFixture.Commit, RawCoreSha256 = Hash(raw), LoadedCoreSha256 = Hash(loaded),
            RawPdbSha256 = Hash(Path.ChangeExtension(raw, ".pdb")),
            LoadedPdbSha256 = Hash(Path.ChangeExtension(loaded, ".pdb")),
            OriginalManifestSha256 = Hash(Path.Combine(StaticDataFixture.DirectoryPath, "manifest.json")),
            OriginalFiles = new StaticDataFixture().Manifest["files"],
            Inputs = WeaponCases.All.Take(2).Select(c => new
                { c.Id, Sha256 = StaticDataFixture.Hash(WeaponCases.Input(c)) }),
            Sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = Hash(Path.Combine(root, "oracle/raw/src/src/NEngine.Core", p.Key)) }),
            Locks = new[] { "global.json", "tests/NEngine.Integration.Tests/packages.lock.json",
                "docs/requests/T155/packages.lock.json" }.Select(p => new
                { Path = p, Sha256 = Hash(Path.Combine(root, p)) }),
        };
    }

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
