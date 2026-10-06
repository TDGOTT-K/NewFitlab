using System.Collections.Concurrent;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

public sealed class WarpSourceAbsenceTests(ITestOutputHelper output)
{
    private sealed record ObservedCase(EveFitInstancePlan Plan, string SealedKey,
        string TypeDogmaSha256, string DefinitionsSha256);
    private static readonly ConcurrentDictionary<bool, ObservedCase> Observed = new();

    [Fact]
    public void Absent_skill_with_defaults_keeps_frozen_and_native_contracts()
        => Two_new_absent_skill_controls_keep_frozen_and_native_contracts(false);

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Two_new_absent_skill_controls_keep_frozen_and_native_contracts(bool removeDefault)
    {
        var runtime = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime");
        var before = Bytes(runtime);
        var files = new StaticDataFixture();
        var request = WarpSourceFixture.Request(files, 447);
        var original = new StaticDataFixture();
        RemoveDogma(files);
        if (removeDefault)
            PropulsionFixture.Mutate(files, "dogmaAttributes", 317, row => Assert.True(row.Remove("defaultValue")));
        Assert.Equal(31, files.Content.Count);
        foreach (var (path, bytes) in original.Content)
            if (path != StaticDataFixture.MainPath("typeDogma")
                && (!removeDefault || path != StaticDataFixture.MainPath("dogmaAttributes")))
                Assert.Equal(bytes, files.Content[path]);
        var rawMutation = MutationIdentity(original, files, removeDefault);
        using var fixture = new WarpSourceFixture("new-absent-skill-" + removeDefault, files, request);
        Assert.Null(fixture.Admission.Error); Assert.Null(fixture.Instances!.Error);
        var sealedKey = WarpSourceStorage.SealedContentKey(files);
        var originalSealedKey = WarpSourceStorage.SealedContentKey(original);
        Assert.NotEqual(originalSealedKey, sealedKey);
        Assert.Equal(StaticDataFixture.SourceHash, fixture.Plan.SourceManifestSha256);
        Assert.Equal(StaticDataFixture.Hash(files.ManifestBytes), fixture.Plan.Binding.ManifestSha256);
        Assert.Equal(files.Manifest["subsetSha256"]!.GetValue<string>(), fixture.Plan.SubsetSha256);
        Assert.NotEqual(original.Binding.ManifestSha256, fixture.Plan.Binding.ManifestSha256);
        var originalData = original.Admit();
        Assert.NotSame(originalData, fixture.Data); Assert.NotSame(originalData.Records, fixture.Data.Records);
        Assert.Equal(originalData.SourceManifestSha256, fixture.Data.SourceManifestSha256);
        Assert.NotEqual(originalData.SubsetSha256, fixture.Data.SubsetSha256);
        Assert.NotEqual(originalData.Binding.ManifestSha256, fixture.Data.Binding.ManifestSha256);
        var observed = new ObservedCase(fixture.Plan, sealedKey,
            StaticDataFixture.Hash(files.Content[StaticDataFixture.MainPath("typeDogma")]),
            StaticDataFixture.Hash(files.Content[StaticDataFixture.MainPath("dogmaAttributes")]));
        var item = Assert.Single(fixture.Plan.Instances, i => i.Id == "skill.3435");
        Assert.Equal(3435, item.TypeId); Assert.Equal(272, item.GroupId); Assert.Equal(16, item.CategoryId);
        Assert.Equal("pilot", item.OwnerId); Assert.Equal("ship", item.ShipId); Assert.Equal("pilot", item.LocationId);
        Assert.Null(item.OtherId); Assert.True(item.Online); Assert.False(item.Overheated);
        Assert.Same(fixture.Data.Types.Single(t => t.Record.Id == 3435).Record, item.TypeSource);
        var state = Assert.Single(fixture.Plan.DeclaredStates, s => s.InstanceId == item.Id);
        Assert.False(state.Active); Assert.Null(state.SlotIndex); Assert.Empty(item.RequiredSkills);
        Assert.Equal(5, item.Attributes[280].Value); Assert.Equal("pilot_skill_level", item.Attributes[280].Origin);
        Assert.Same(item.TypeSource, item.Attributes[280].Source);
        Assert.Equal(0.01, item.Attributes[161].Value); Assert.Same(item.TypeSource, item.Attributes[161].Source);
        Assert.Equal(new[] { 161, 280 }, item.Attributes.Keys.Order());
        Assert.False(fixture.Data.TryGetRecord(EveStaticTable.TypeDogma, 3435, out var missingRecord));
        Assert.Null(missingRecord); Assert.DoesNotContain(fixture.Data.TypeDogma, d => d.Record.Id == 3435);
        foreach (var instance in fixture.Plan.Instances.Where(i => i.TypeId != 0))
        {
            Assert.Same(fixture.Data.Types.Single(t => t.Record.Id == instance.TypeId).Record, instance.TypeSource);
            var actualState = Assert.Single(fixture.Plan.DeclaredStates, s => s.InstanceId == instance.Id);
            if (instance.CategoryId is 6 or 16)
            { Assert.False(actualState.Active); Assert.Null(actualState.SlotIndex); }
        }
        Assert.True(Observed.TryAdd(removeDefault, observed));
        if (Observed.TryGetValue(!removeDefault, out var other))
        {
            Assert.NotSame(other.Plan, fixture.Plan); Assert.NotSame(other.Plan.Data, fixture.Data);
            Assert.NotSame(other.Plan.Data.Records, fixture.Data.Records);
            Assert.Equal(other.Plan.SourceManifestSha256, fixture.Plan.SourceManifestSha256);
            Assert.NotEqual(other.Plan.SubsetSha256, fixture.Plan.SubsetSha256);
            Assert.NotEqual(other.Plan.Binding.ManifestSha256, fixture.Plan.Binding.ManifestSha256);
            Assert.NotEqual(other.SealedKey, sealedKey);
            Assert.Equal(other.TypeDogmaSha256, observed.TypeDogmaSha256);
            Assert.NotEqual(other.DefinitionsSha256, observed.DefinitionsSha256);
            Assert.NotSame(other.Plan.Instances.Single(i => i.Id == item.Id).TypeSource, item.TypeSource);
        }
        var expected = WarpSourceReference.Run(fixture);
        Assert.True(expected.Store.Contains("types", 3435)); Assert.False(expected.Store.Contains("typeDogma", 3435));
        var definitions = Definitions(fixture, expected, removeDefault);
        var native = WarpSourceReference.Native(fixture);
        Assert.DoesNotContain(native.Coverage, c => c.SourceId == item.Id);
        Assert.Same(state, fixture.Plan.DeclaredStates.Single(s => s.InstanceId == item.Id));
        fixture.Save("absence-contract.json", new
        {
            removeDefault, definitions, rawMutation, originalSealedKey, sealedKey, fixture.Plan.SourceManifestSha256,
            fixture.Plan.SubsetSha256, fixture.Plan.Binding.ManifestSha256,
            item.Id, item.TypeId, item.GroupId, item.CategoryId,
            item.TypeSource, declaredState = state, instanceOrdinal = fixture.Plan.Instances.ToList().IndexOf(item),
            typeDogmaPresent = false, sourceCoverageRows = 0,
            AnalyzeFailure = PropulsionReference.Failure(expected.AnalyzeFailure),
            CompileFailure = PropulsionReference.Failure(expected.CompileFailure),
            returnedAnalysis = expected.Analysis is not null, returnedSnapshot = expected.Snapshot is not null,
            roots = expected.Snapshot?.EvaluationKeys.Count,
            nativeHasPlan = native.Plan is not null, native.Error
        });
        // Unexpected public throws are preserved as failures, not guessed into a successful comparison.
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        Assert.DoesNotContain(expected.Analysis.Coverage, c => c.SourceId == item.Id);
        var application = WarpSourceReference.Application(fixture, expected);
        Assert.Equal(native.Coverage.Select(c => (c.InstanceOrdinal, c.EffectOrdinal, c.EffectId, c.State)),
            application.Coverage.Select(c => (c.InstanceOrdinal, c.EffectOrdinal, c.EffectId, c.State)));
        Assert.Equal(native.Error?.Code, application.Error?.Code);
        if (expected.Snapshot is null)
        {
            var error = Assert.IsType<EngineException>(expected.CompileFailure);
            Assert.Equal("EVE_COMPILE_COVERAGE", error.Code);
            Assert.Equal("Only admitted, resource-valid fixed fitting graphs can be compiled.", error.Message);
            Assert.Null(error.Details); Assert.Null(error.Issues); Assert.Null(expected.Traces);
            Assert.Null(application.Plan); Assert.NotNull(application.Error);
        }
        else
        {
            Assert.Null(expected.CompileFailure); Assert.Empty(expected.Analysis.Errors);
            Assert.Empty(expected.Analysis.Warnings); WarpSourceTests.Success(fixture, application, 447);
            Assert.DoesNotContain(expected.Snapshot.Graph.Modifiers, m => m.SourceId == item.Id);
        }
        fixture.Complete();
        output.WriteLine($"T191_ABSENCE process={Environment.ProcessId}; removeDefault={removeDefault}; "
            + $"runtime_before={before}; native_rows={native.Coverage.Count}; "
            + $"public_rows={expected.Analysis.Coverage.Count}; definitions={fixture.Data.Attributes.Count}; "
            + $"roots={expected.Snapshot?.EvaluationKeys.Count}; has_plan={native.Plan is not null}");
    }

    private static object MutationIdentity(StaticDataFixture original, StaticDataFixture files, bool removed)
    {
        var dogma = StaticDataFixture.MainPath("typeDogma");
        Assert.Equal("333654af989d7d4e4315235bad5345d46b46559a11783697af0b67461e19a5a8",
            StaticDataFixture.Hash(original.Content[dogma]));
        Assert.Equal("ef0ce5faee685755172bc0ebce9dd08f85e22ace2820701b47e03dad1844052f",
            StaticDataFixture.Hash(files.Content[dogma]));
        var definitions = StaticDataFixture.MainPath("dogmaAttributes");
        var before = StaticDataFixture.Lines(original.Content[definitions]);
        var after = StaticDataFixture.Lines(files.Content[definitions]);
        Assert.Equal(before.Count, after.Count);
        var changes = 0;
        for (var i = 0; i < before.Count; i++)
        {
            var row = JsonNode.Parse(before[i])!.AsObject();
            if (removed && row["_key"]!.GetValue<int>() == 317)
            {
                Assert.True(row.Remove("defaultValue")); changes++;
                Assert.True(JsonNode.DeepEquals(row, JsonNode.Parse(after[i])));
            }
            else Assert.Equal(before[i], after[i]);
        }
        Assert.Equal(removed ? 1 : 0, changes);
        return new { typeDogma = StaticDataFixture.Hash(files.Content[dogma]),
            definitions = StaticDataFixture.Hash(files.Content[definitions]), removedDefaultOccurrences = changes,
            preservedAllOtherRawLines = true };
    }

    private static object Definitions(WarpSourceFixture fixture, WarpSourceObserved expected, bool removed)
    {
        Assert.Equal(1126, fixture.Data.Attributes.Count);
        var defaults = 0;
        foreach (var definition in fixture.Data.Attributes)
        {
            var id = definition.Record.Id;
            Missing(Assert.Throws<EngineException>(() => expected.Store.Attribute(3435, id)), id);
            var raw = fixture.Data.Attribute(3435, id);
            Assert.Equal(EveAttributeValueStatus.ValueMissing, raw.Status);
            Assert.Null(raw.Value); Assert.Null(raw.Source); Assert.Equal(EveAttributeValueOrigin.None, raw.Origin);
            Assert.Equal(definition.UnitId, raw.UnitId);
            var fallback = fixture.Data.Attribute(3435, id, allowDeclaredDefault: true);
            Assert.Equal(definition.UnitId, fallback.UnitId);
            if (definition.DefaultValue is { } number)
            {
                defaults++;
                var frozen = expected.Store.Attribute(3435, id, allowDeclaredDefault: true);
                StaticDataFixture.Bits(number, frozen.Value); StaticDataFixture.Bits(frozen.Value, fallback.Value);
                Assert.Equal(EveAttributeValueStatus.Available, fallback.Status);
                Assert.Equal(EveAttributeValueOrigin.DeclaredDefault, fallback.Origin);
                Assert.Same(definition.Record, fallback.Source); Assert.Equal(definition.UnitId, frozen.UnitId);
                Assert.Equal(definition.Name, frozen.Name); Assert.Equal(id, frozen.AttributeId);
                Assert.Equal(3435, frozen.TypeId); Assert.Equal(3503375, frozen.BuildNumber);
                Assert.Equal("declared_attribute_default", frozen.Origin);
                Assert.Equal("dogmaAttributes", frozen.SourceTable);
                Assert.Equal(expected.Store.Source("dogmaAttributes", id).Line, frozen.SourceLine);
            }
            else
            {
                Assert.True(removed); Assert.Equal(317, id); Assert.Equal(105, definition.UnitId);
                Missing(Assert.Throws<EngineException>(() => expected.Store.Attribute(3435, id, true)), id);
                Assert.Equal(EveAttributeValueStatus.ValueMissing, fallback.Status);
                Assert.Null(fallback.Value); Assert.Null(fallback.Source);
                Assert.Equal(EveAttributeValueOrigin.None, fallback.Origin);
            }
        }
        Assert.Equal(removed ? 1125 : 1126, defaults);
        return new { count = 1126, explicitMissing = 1126, declaredDefaults = defaults,
            missingDefaults = 1126 - defaults, strictDefinitionSourceSame = true,
            missingCode = "SDE_ATTRIBUTE_MISSING", nullDetailsIssues = true,
            allDefaultValueBitsCompared = true };
    }

    private static void Missing(EngineException error, int attribute)
    {
        Assert.Equal("SDE_ATTRIBUTE_MISSING", error.Code);
        Assert.Equal($"type 3435 has no explicit attribute {attribute}.", error.Message);
        Assert.Null(error.Details); Assert.Null(error.Issues);
    }

    private static void RemoveDogma(StaticDataFixture files)
    {
        var count = 0;
        foreach (var path in files.Content.Keys.Where(p => Path.GetFileName(p) == "typeDogma.jsonl").ToArray())
        {
            var lines = Encoding.UTF8.GetString(files.Content[path]).Split('\n');
            var keep = new List<string>();
            foreach (var line in lines)
            {
                if (!string.IsNullOrWhiteSpace(line) && JsonNode.Parse(line)!["_key"]!.GetValue<int>() == 3435)
                {
                    count++;
                    Assert.Equal("1ff09d7e4890ab3064c08e2fd19f47f3d77b4ebbbe11c182d8d78e16abd7e65a",
                        StaticDataFixture.Hash(Encoding.UTF8.GetBytes(line)));
                }
                else keep.Add(line);
            }
            files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', keep));
        }
        Assert.Equal(1, count);
    }

    private static long Bytes(string directory)
        => Directory.Exists(directory)
            ? new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
}
