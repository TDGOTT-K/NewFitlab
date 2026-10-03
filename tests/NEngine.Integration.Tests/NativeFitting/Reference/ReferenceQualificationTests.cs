using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Reference;

public sealed class ReferenceQualificationTests(FrozenFitReference reference) : IClassFixture<FrozenFitReference>
{
    public static TheoryData<string, ReferenceVariant, int, int, int, int> SuccessfulCases => new()
    {
        { "rifter-example-skills", ReferenceVariant.Original, 16, 178, 67, 330 },
        { "rifter-example-skills", ReferenceVariant.Offline, 16, 178, 65, 329 },
        { "rifter-example-skills", ReferenceVariant.Active, 16, 179, 67, 331 },
        { "rifter-example-skills", ReferenceVariant.Overheated, 16, 179, 68, 331 },
        { "rifter-example-skills", ReferenceVariant.Reversed, 16, 178, 67, 330 },
        { "caracal-heavy-example-skills", ReferenceVariant.Original, 19, 178, 111, 503 },
        { "caracal-heavy-example-skills", ReferenceVariant.Offline, 19, 178, 105, 501 },
        { "caracal-heavy-example-skills", ReferenceVariant.Active, 19, 179, 111, 505 },
        { "caracal-heavy-example-skills", ReferenceVariant.Overheated, 19, 179, 112, 505 },
        { "caracal-heavy-example-skills", ReferenceVariant.Reversed, 19, 178, 111, 503 },
        { "caracal-heavy-example-skills", ReferenceVariant.AllActive, 19, 179, 111, 513 },
        { "caracal-heavy-example-skills", ReferenceVariant.AllOverheated, 19, 179, 116, 513 },
    };

    [Theory]
    [MemberData(nameof(SuccessfulCases))]
    public void PublicReferenceRetainsCommonInstancesAndAllObservedRoots(string name, ReferenceVariant variant,
        int items, int definitions, int edges, int roots)
    {
        var bytes = reference.Request(name, variant);
        var result = reference.Qualify(bytes);
        Assert.Null(result.Rejection); Assert.True(result.Analysis.StaticCoverageComplete);
        Assert.Empty(result.Analysis.Errors); Assert.Empty(result.Analysis.Warnings);
        var snapshot = Assert.IsType<EveFittingGraphSnapshot>(result.Snapshot);
        Assert.Equal(items, snapshot.Graph.Items.Count); Assert.Equal(definitions, snapshot.Graph.Definitions.Count);
        Assert.Equal(edges, snapshot.Graph.Modifiers.Count); Assert.Equal(roots, snapshot.EvaluationKeys.Count);
        Assert.Equal(reference.Store.Manifest.Source.Sha256, snapshot.Source.ArchiveSha256);
        Assert.Equal(reference.Store.Manifest.IndexSha256, snapshot.Source.IndexSha256);
        Assert.Equal(result.Analysis.FitHash, snapshot.FitHash);
        Assert.Equal(result.Analysis.Attributes.Keys.Order(StringComparer.Ordinal), snapshot.EvaluationKeys);
        ReferenceProjection.Instances(reference, snapshot, reference.Input.Plan(bytes));
        // Analyze observes the pre-Compact graph. Re-evaluate the exported Compact graph independently.
        var exported = snapshot.EvaluateBase(snapshot.Source);
        Assert.Equal(snapshot.EvaluationKeys, exported.Keys.Order(StringComparer.Ordinal));
        foreach (var key in snapshot.EvaluationKeys)
        {
            ReferenceTrace.Equal(result.Analysis.Attributes[key], exported[key]);
            ReferenceTrace.Equal(result.Analysis.Attributes[key], result.BaseTraces![key]);
        }
    }

    [Theory]
    [InlineData(ReferenceVariant.AllActive, 1)]
    [InlineData(ReferenceVariant.AllOverheated, 2)]
    public void OriginalBatchStateRejectionsRemainExact(ReferenceVariant variant, int errors)
    {
        var result = reference.Qualify(reference.Request("rifter-example-skills", variant));
        Assert.Equal("EVE_COMPILE_COVERAGE", result.Rejection);
        Assert.Null(result.Snapshot); Assert.Null(result.BaseTraces);
        Assert.True(result.Analysis.StaticCoverageComplete); Assert.Empty(result.Analysis.Warnings);
        Assert.Equal(errors, result.Analysis.Errors.Count);
        var active = result.Analysis.Errors[0];
        Assert.Equal("MODULE_ACTIVE_NOT_APPLICABLE", active.Code); Assert.Equal("gyro1", active.InstanceId);
        Assert.Equal("Requested Active on a module with no declared activation effect.", active.Message);
        Assert.Null(active.Details);
        if (errors == 1) return;
        var hot = result.Analysis.Errors[1];
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", hot.Code); Assert.Equal("gyro1", hot.InstanceId);
        Assert.Equal("Requested Overheated on a module with no declared overload effect.", hot.Message);
        Assert.Null(hot.Details);
    }

    [Theory]
    [InlineData("rifter-example-skills", ReferenceVariant.Original, 35, "module.gun1", 16)]
    [InlineData("rifter-example-skills", ReferenceVariant.Offline, 35, "module.gun2", 16)]
    [InlineData("rifter-example-skills", ReferenceVariant.Reversed, 35, "module.gyro1", 16)]
    [InlineData("caracal-heavy-example-skills", ReferenceVariant.Original, 17, "skill.3321", 660)]
    [InlineData("caracal-heavy-example-skills", ReferenceVariant.Offline, 17, "skill.3321", 660)]
    public void ExistingExplicitConsumerReportsRealAdapterBoundary(string name, ReferenceVariant variant,
        int index, string source, int effect)
    {
        var bytes = reference.Request(name, variant);
        var result = reference.Qualify(bytes);
        var snapshot = Assert.IsType<EveFittingGraphSnapshot>(result.Snapshot);
        var plan = reference.Input.Plan(bytes);
        // The frozen graph contains online resource and imperative skill edges outside this existing consumer.
        // Preserve the real rejection; never remove these edges to obtain a successful native result.
        var selections = snapshot.Graph.Modifiers.Select(m => new EveNativeEffectSelection(m.SourceId, m.EffectId))
            .Distinct().ToArray();
        var actual = EveNativeGraphAdmission.Compile(plan, plan.Data, selections,
            snapshot.EvaluationKeys.Take(256).Select(FrozenFitReference.Root).ToArray());
        Assert.Null(actual.Query);
        Assert.Equal(EveNativeGraphFailure.RequiresAdapter, actual.Error!.Category);
        Assert.Equal(index, actual.Error.SelectionIndex); Assert.Equal($"selections[{index}]", actual.Error.Path);
        Assert.Null(actual.Error.EffectError); Assert.Equal(NEngine.Dogma.GraphError.None, actual.Error.GraphError);
        Assert.Equal("", actual.Error.Location);
        Assert.Equal(new EveNativeEffectSelection(source, effect), selections[index]);
    }

    [Fact]
    public void CompleteSourceDefinitionsRemainIndependentlyBound()
    {
        var data = reference.Input.Data;
        Assert.Equal(1126, reference.Definitions.Count);
        Assert.Equal(StaticDataFixture.Commit, data.Binding.SourceCommit);
        Assert.Equal(StaticDataFixture.Archive, data.Binding.OfficialArchiveSha256);
        Assert.Equal(StaticDataFixture.Hash(reference.Input.Original.ManifestBytes), data.Binding.ManifestSha256);
        foreach (var file in data.Files)
        {
            var bytes = reference.Input.Original.Content[file.Path];
            Assert.Equal(file.Bytes, bytes.Length); Assert.Equal(file.Sha256, StaticDataFixture.Hash(bytes));
            Assert.Equal(file.GitBlob, StaticDataFixture.Blob(bytes));
        }
        foreach (var record in data.Records)
            foreach (var source in record.Sources)
            {
                var bytes = reference.Input.Original.Content[source.File.Path];
                Assert.Equal(source.RawLine, StaticDataFixture.Lines(bytes)[source.Line - 1]);
                Assert.Equal(record.Id, source.Raw.GetProperty("_key").GetInt32());
            }
    }
}
