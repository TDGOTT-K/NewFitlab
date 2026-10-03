using System.Text.Json;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Static;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Reference;

public sealed class ReferenceSnapshotTests(FrozenFitReference reference) : IClassFixture<FrozenFitReference>
{
    [Theory]
    [MemberData(nameof(ReferenceQualificationTests.SuccessfulCases), MemberType = typeof(ReferenceQualificationTests))]
    public void EveryPublicRootAndVisibleFieldSurvivesExistingSnapshotConsumer(string name, ReferenceVariant variant,
        int items, int definitions, int edges, int roots)
    {
        var expected = reference.Qualify(reference.Request(name, variant));
        var snapshot = Assert.IsType<EveFittingGraphSnapshot>(expected.Snapshot);
        var json = JsonSerializer.Serialize(snapshot, Wire.Json);
        var binding = new StaticSnapshotBinding(snapshot.Version, snapshot.Source.BuildNumber,
            snapshot.Source.ArchiveSha256, snapshot.Source.IndexSha256, snapshot.Source.RuleVersion,
            snapshot.FitHash, snapshot.GraphHash);
        var compared = new List<string>();
        foreach (var batch in snapshot.EvaluationKeys.Chunk(256))
        {
            var admission = StaticSnapshotAdmission.Compile(json, binding,
                batch.Select(FrozenFitReference.Root).ToArray());
            Assert.Equal(StaticAdmissionError.None, admission.Error);
            var query = Assert.IsType<AdmittedStaticQuery>(admission.Value);
            Assert.Equal(items, query.Snapshot.Items.Count);
            Assert.Equal(definitions, query.Snapshot.Definitions.Count);
            Assert.Equal(edges, query.Snapshot.Modifiers.Count);
            Assert.Equal(roots, query.Snapshot.EvaluationKeys.Count);
            Metadata(snapshot, query.Snapshot);
            var results = query.Evaluate();
            Assert.Equal(-1, results.FirstFaultIndex); Assert.Equal(-1, query.UnsupportedQueryIndex);
            Assert.Equal(Enumerable.Range(0, batch.Length), results.CompletedRootIndices);
            for (var i = 0; i < batch.Length; i++)
            {
                var value = results[i]; var trace = expected.Analysis.Attributes[batch[i]];
                Assert.Equal(i, value.RequestIndex); Assert.Equal(query.Queries[i], value.Query);
                Assert.Equal(StaticQueryStatus.Success, value.Status);
                Assert.Equal(NEngine.Kernel.Attributes.AttributeFault.None, value.Fault);
                Assert.Equal(BitConverter.DoubleToInt64Bits(trace.Value), value.ValueBits);
                StaticSnapshotAssertions.Metadata(snapshot, value, batch[i]);
                compared.Add(batch[i]);
            }
        }
        Assert.Equal(snapshot.EvaluationKeys, compared);
    }

    private static void Metadata(EveFittingGraphSnapshot expected, StaticSnapshotMetadata actual)
    {
        Assert.Equal(expected.Version, actual.Version); Assert.Equal(expected.FitHash, actual.FitHash);
        Assert.Equal(expected.GraphHash, actual.GraphHash);
        Assert.Equal(expected.BaseTracesHash, actual.BaseTracesHash);
        Assert.Equal(expected.EvaluationKeys, actual.EvaluationKeys);
        Assert.Equal(expected.Graph.Definitions.Keys.Order(), actual.Definitions.Keys.Order());
        foreach (var (id, e) in expected.Graph.Definitions)
        {
            var a = actual.Definitions[id];
            Assert.Equal(e.Id, a.Id); Assert.Equal(e.Name, a.Name); Assert.Equal(e.UnitId, a.UnitId);
            StaticDataFixture.Bits(e.DefaultValue, a.DefaultValue); Assert.Equal(e.Stackable, a.Stackable);
            Assert.Equal(e.MinAttributeId, a.LowerBoundAttributeId);
            Assert.Equal(e.MaxAttributeId, a.UpperBoundAttributeId);
        }
        Assert.Equal(expected.Graph.Items.Select(i => i.Id), actual.Items.Keys);
        foreach (var e in expected.Graph.Items)
        {
            var a = actual.Items[e.Id];
            Assert.Equal(e.TypeId, a.TypeId); Assert.Equal(e.GroupId, a.GroupId);
            Assert.Equal(e.CategoryId, a.CategoryId);
            Assert.Equal(e.OwnerId, a.OwnerId); Assert.Equal(e.ShipId, a.ShipId);
            Assert.Equal(e.LocationId, a.LocationId); Assert.Equal(e.OtherId, a.OtherId);
            Assert.Equal(e.Online, a.Online); Assert.Equal(e.Overheated, a.Overheated);
            Assert.Equal(e.RequiredSkills.OrderBy(p => p.Key), a.RequiredSkills.OrderBy(p => p.Key));
            Assert.Equal(e.Attributes.Keys.Order(), a.Attributes.Keys.Order());
            foreach (var (id, value) in e.Attributes)
            {
                StaticDataFixture.Bits(value.Value, a.Attributes[id].Value);
                Assert.Equal(value.Origin, a.Attributes[id].Origin);
            }
        }
        Assert.Equal(expected.Graph.Modifiers.Select(e => e.Id), actual.Modifiers.Select(e => e.Id));
        for (var i = 0; i < actual.Modifiers.Count; i++)
        {
            var e = expected.Graph.Modifiers[i]; var a = actual.Modifiers[i];
            Assert.Equal(e.SourceId, a.SourceId); Assert.Equal(e.SourceAttribute, a.SourceAttributeId);
            Assert.Equal(e.TargetId, a.TargetId); Assert.Equal(e.TargetAttribute, a.TargetAttributeId);
            Assert.Equal(e.Operation, a.Operation); Assert.Equal(e.EffectId, a.EffectId);
            Assert.Equal(e.PenaltyEligible, a.PenaltyEligible); Assert.Equal(e.PenaltyGroup, a.PenaltyGroup);
            Formula(e.Formula, a.Formula);
        }
    }

    private static void Formula(DogmaFormula? expected, StaticFormulaMetadata? actual)
    {
        if (expected is null) { Assert.Null(actual); return; }
        Assert.NotNull(actual); Assert.Equal(expected.Operation, actual.Operation);
        StaticDataFixture.Bits(expected.Constant, actual.Constant);
        Assert.Equal(expected.ItemId, actual.ItemId); Assert.Equal(expected.AttributeId, actual.AttributeId);
        Assert.Equal(expected.RequirePositive, actual.RequirePositive);
        Assert.Equal(expected.Arguments.Count, actual.Arguments.Count);
        for (var i = 0; i < expected.Arguments.Count; i++) Formula(expected.Arguments[i], actual.Arguments[i]);
    }
}
