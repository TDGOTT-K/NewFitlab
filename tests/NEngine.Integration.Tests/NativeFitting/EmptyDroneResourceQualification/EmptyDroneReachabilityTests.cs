using System.Text;
using System.Text.Json.Nodes;
using System.IO.Compression;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;

public sealed class EmptyDroneReachabilityTests
{
    [Fact]
    public void Nonfinite_source_cannot_pass_frozen_import_or_native_admission()
    {
        var changes = new JsonArray(); var invalid = EmptyDroneFixture.Files("nonfinite", changes);
        var input = MixedTailCases.Input(new("nonfinite"));
        var directory = Path.Combine(StaticDataFixture.Root, "artifacts/T172/nonfinite", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
        File.WriteAllBytes(Path.Combine(directory, "manifest.json"), invalid.ManifestBytes);
        EmptyDroneObservation.Save(directory, "controls.json", changes);
        foreach (var (path, bytes) in invalid.Content)
        {
            var target = Path.Combine(directory, "files", path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.WriteAllBytes(target, bytes);
        }
        using var baseline = new WeaponFixture(EmptyDroneFixture.Files("natural", new JsonArray()), input);
        // Independently controlled derived Store, with the original baseline import explicitly retained.
        var sourcePath = Path.Combine(directory, "derived-tables"); Directory.CreateDirectory(sourcePath);
        foreach (var path in Directory.GetFiles(Path.Combine(baseline.DirectoryPath, "data")))
            File.Copy(path, Path.Combine(sourcePath, Path.GetFileName(path)));
        File.Copy(Path.Combine(baseline.DirectoryPath, "fixture.zip"), Path.Combine(directory, "baseline.zip"));
        var definitionPath = Path.Combine(sourcePath, "dogmaAttributes.jsonl");
        var original = File.ReadAllBytes(definitionPath);
        var lines = StaticDataFixture.Lines(original); var changed = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var row = JsonNode.Parse(lines[i])!.AsObject();
            if (row["_key"]!.GetValue<int>() != 352) continue;
            row["defaultValue"] = JsonNode.Parse("1e400"); lines[i] = row.ToJsonString(); changed++;
        }
        Assert.Equal(1, changed);
        File.WriteAllBytes(definitionPath, Encoding.UTF8.GetBytes(string.Join('\n', lines) + "\n"));
        object Identity() => Directory.GetFiles(sourcePath).Order(StringComparer.Ordinal)
            .Select(p => new { Path = p, Bytes = new FileInfo(p).Length,
                Sha256 = StaticDataFixture.Hash(File.ReadAllBytes(p)) }).ToArray();
        var before = Identity(); EmptyDroneObservation.Save(directory, "store-before.json", before);
        string? storePath = null;
        var importFailure = EmptyDroneObservation.Run(() => storePath = Import(directory, sourcePath));
        EmptyDroneObservation.Save(directory, "observed.json", new { importFailure,
            PublicAnalyzeExecuted = false, PublicCompileExecuted = false,
            Reason = "Frozen SdeCompiler rejects the nonfinite source before a usable SdeStore exists.",
            BaselineDefinitionSha256 = StaticDataFixture.Hash(original),
            AlteredDefinitionSha256 = StaticDataFixture.Hash(File.ReadAllBytes(definitionPath)),
            Runtime = typeof(EveFitting).Assembly.Location,
            CoreSha256 = StaticDataFixture.Hash(File.ReadAllBytes(typeof(EveFitting).Assembly.Location)),
            CorePdbSha256 = StaticDataFixture.Hash(File.ReadAllBytes(
                Path.ChangeExtension(typeof(EveFitting).Assembly.Location, ".pdb"))) });
        var after = Identity(); EmptyDroneObservation.Save(directory, "store-after.json", after);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(before),
            System.Text.Json.JsonSerializer.Serialize(after));
        Assert.Null(storePath); Assert.NotNull(importFailure);
        Assert.Equal(typeof(EngineException).FullName, importFailure.Type);
        Assert.Equal("SDE_NON_FINITE", importFailure.Code);
        Assert.Equal("1e400", importFailure.Message);
        Assert.Null(importFailure.Details); Assert.Null(importFailure.Issues);
        var admitted = invalid.Compile();
        EmptyDroneObservation.Save(directory, "native-admission.json", admitted);
        Assert.Null(admitted.Data); Assert.NotNull(admitted.Error);
        Assert.Equal(NEngine.Admission.EveStaticData.EveStaticDataFailure.NonFinite, admitted.Error.Category);
        Assert.Equal(352, admitted.Error.Id); Assert.Equal("defaultValue", admitted.Error.Field);
        Assert.Equal("Non-finite JSON number.", admitted.Error.Detail);
        Assert.Equal(0, baseline.Plan.Definitions.Single(d => d.Record.Id == 352).DefaultValue);
    }

    private static string Import(string directory, string tables)
    {
        var archive = Path.Combine(directory, "altered.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            foreach (var path in Directory.GetFiles(tables, "*.jsonl").Order(StringComparer.Ordinal))
            {
                var entry = zip.CreateEntry(Path.GetFileName(path));
                entry.LastWriteTime = new DateTimeOffset(2026, 9, 10, 11, 9, 4, TimeSpan.Zero);
                using var stream = entry.Open(); using var sourceStream = File.OpenRead(path);
                sourceStream.CopyTo(stream);
            }
        using var read = ZipFile.OpenRead(archive);
        var source = new SdeSourceLock
        {
            Dataset = "eve-online-sde", BuildNumber = 3503375, ReleaseDate = "2026-09-10T11:09:04Z",
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t172-nonfinite-control",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length),
            Sha256Provenance = "Independent synthetic nonfinite source control; baseline bytes preserved.",
        };
        var output = Path.Combine(directory, "store");
        SdeCompiler.Import(archive, source, output); return output;
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void Existing_scopes_do_not_plan_or_consume_the_new_suffix(int scope)
    {
        using var fixture = new WeaponFixture(EmptyDroneFixture.Files("count-unit", new JsonArray()),
            MixedTailCases.Input(new("old-scope")));
        var instances = fixture.Plan;
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(instances, fixture.Data);
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances);
        var planning = scope switch
        {
            0 => EveOrdinaryQualificationPlanning.Create(app),
            1 => EveOrdinaryQualificationPlanning.CreateWithGroups(app),
            2 => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, charge),
            3 => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(app, charge),
            _ => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(app, charge),
        };
        var plan = Assert.IsType<EveOrdinaryQualificationPlan>(planning.Plan);
        Assert.DoesNotContain(plan.RootPlan.Roots, r => r.AttributeId is 352 or 283 or 1271);
        var query = EmptyDroneFixture.Query(plan, [new("ship", 49)]);
        foreach (var explain in new[] { false, true })
        {
            var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, session);
            Assert.True(result.IsComplete); Assert.Equal(scope, (int)result.Scope);
            Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 352 or 283 or 1271);
            Assert.DoesNotContain(result.Resources, r => r.Id is "droneBay" or "droneBandwidth" or "activeDrones");
            if (explain) Assert.Single(session.CompleteUserExplanation(true).Reads);
            else Assert.Single(session.CompleteUserEvaluation(true).CompletedRootIndices);
        }
    }

    [Fact]
    public void Constructor_deconstruction_and_original_enum_positions_remain_available()
    {
        const System.Reflection.BindingFlags constructors = System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic;
        Assert.Equal(new[] { 5, 6, 7, 8, 9, 10 }, typeof(EveOrdinaryQualificationPlan).GetConstructors(constructors)
            .Select(c => c.GetParameters().Length).Order());
        Assert.Equal(new[] { 6, 7, 8, 9, 10 }, typeof(EveOrdinaryQualificationResult).GetConstructors(constructors)
            .Select(c => c.GetParameters().Length).Order());
        Assert.Equal(6, typeof(EveOrdinaryQualificationFailure).GetMethod("Deconstruct")!.GetParameters().Length);
        Assert.Equal(4, (int)EveOrdinaryQualificationScope
            .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTails);
        Assert.Equal(10, (int)EveOrdinaryQualificationFailureKind.WeaponReload);
        Assert.Equal(11, (int)EveOrdinaryQualificationFailureKind.DroneCount);
        Assert.DoesNotContain(typeof(EveOrdinaryQualificationPlan).GetProperties(),
            p => p.Name == "EmptyDroneResources");
    }
}
