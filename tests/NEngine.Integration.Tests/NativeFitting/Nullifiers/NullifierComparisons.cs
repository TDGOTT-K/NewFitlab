using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

internal static class NullifierComparisons
{
    internal static (NullifierObservation Reference, EveOrdinaryEffectPlan Plan, AdmittedEveNativeQuery Query)
        Compare(NullifierFixture f)
    {
        f.Admit(); Sources(f); var reference = f.Observe(); Assert.Null(reference.Failure);
        var result = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = result;
        Assert.Null(result.Error); var plan = Assert.IsType<EveOrdinaryEffectPlan>(result.Plan);
        Coverage(reference.Analysis, result); Assert.Same(f.Plan, plan.InstancePlan);
        Assert.Equal(f.Plan.InputSha256, plan.InputSha256); Assert.Equal(f.Data.Binding, plan.Binding);
        Assert.Equal(f.Data.SubsetSha256, plan.SubsetSha256);
        Assert.Equal(f.Data.SourceManifestSha256, plan.SourceManifestSha256);
        foreach (var expansion in plan.Expansions)
        {
            Assert.Equal(plan.InputSha256, expansion.InputSha256); Assert.Equal(plan.Binding, expansion.Binding);
            Assert.Equal(plan.SubsetSha256, expansion.SubsetSha256);
            Assert.Equal(plan.SourceManifestSha256, expansion.SourceManifestSha256);
            Assert.Same(f.Data.Effects.Single(e => e.Record.Id == expansion.EffectId).Record, expansion.EffectSource);
        }
        var snapshot = Assert.IsType<EveFittingGraphSnapshot>(reference.Snapshot);
        Instances(reference, f.Plan);
        var batches = snapshot.EvaluationKeys.Select(FrozenFitReference.Root).Chunk(256).Select(roots =>
        {
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, plan.Expansions, roots);
            Assert.Null(admitted.Error); var query = Assert.IsType<AdmittedEveNativeQuery>(admitted.Query);
            CheckQuery(reference, f, plan, query); return query;
        }).ToArray();
        Assert.Equal(snapshot.EvaluationKeys,
            batches.SelectMany(q => q.Queries).Select(q => q.ItemId + "/" + q.AttributeId));
        Assert.All(batches, q => Assert.Equal(batches[0].GraphSha256, q.GraphSha256));
        return (reference, plan, batches[0]);
    }

    private static void CheckQuery(NullifierObservation reference, NullifierFixture f,
        EveOrdinaryEffectPlan plan, AdmittedEveNativeQuery query)
    {
        ReferenceProjection.Edges(reference.Snapshot!, query); Roots(reference, query);
        Assert.Same(f.Plan, query.InstancePlan); Assert.Equal(plan.InputSha256, query.InputSha256);
        Assert.Equal(plan.Binding, query.Binding); Assert.Equal(plan.SubsetSha256, query.SubsetSha256);
        Assert.Equal(plan.SourceManifestSha256, query.SourceManifestSha256);
        Assert.Equal(64, query.GraphSha256.Length); Assert.Equal(64, query.SelectionSha256.Length);
        var explanation = query.ExplainInitialEvaluation(); Assert.Same(query, explanation.Query);
        Evaluation(reference, query, explanation.Evaluation);
        Assert.Equal(query.Queries.Count, explanation.Reads.Count);
        foreach (var read in explanation.Reads)
        {
            Assert.Equal(query.Queries[read.RequestIndex].ItemId, read.Key.Item);
            Assert.Equal(query.Queries[read.RequestIndex].AttributeId, read.Key.Attribute);
            Assert.Same(explanation.Evaluation.Results[read.RequestIndex], read.Result);
        }
        foreach (var slot in explanation.Slots)
        {
            Assert.Same(f.Plan.Instances.Single(i => i.Id == slot.Key.Item), slot.Item);
            Assert.Same(f.Plan.Definitions.Single(d => d.Record.Id == slot.Key.Attribute), slot.Definition);
            if (slot.BaseSource is { } source) Assert.NotEmpty(source.Sources);
        }
    }

    internal static void Roots(NullifierObservation reference, AdmittedEveNativeQuery query)
        => ReferenceProjection.Roots(new(reference.Analysis, reference.Snapshot, reference.BaseTraces,
            reference.Failure?.Code), query);

    internal static void Evaluation(NullifierObservation reference, AdmittedEveNativeQuery query,
        EveNativeQueryEvaluation actual)
    {
        Assert.Equal(-1, actual.FirstFaultIndex); Assert.Equal(-1, actual.UnsupportedQueryIndex);
        Assert.Equal(query.Queries.Count, actual.Results.Count);
        Assert.Equal(Enumerable.Range(0, query.Queries.Count), actual.CompletedRootIndices);
        for (var i = 0; i < actual.Results.Count; i++)
        {
            var value = actual.Results[i]; var root = query.Queries[i];
            var expected = reference.BaseTraces![root.ItemId + "/" + root.AttributeId];
            Assert.Equal(i, value.RequestIndex); Assert.Equal(root, value.Query);
            Assert.Equal(StaticQueryStatus.Success, value.Status);
            Assert.Equal(NEngine.Kernel.Attributes.AttributeFault.None, value.Fault);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Value), value.ValueBits);
            Assert.Equal(expected.Origin, value.Origin); Assert.Equal(expected.Name, value.Definition!.Name);
            Assert.Equal(expected.UnitId, value.Definition.UnitId);
        }
    }

    internal static void NullifierEdges(NullifierFixture f, EveOrdinaryEffectPlan plan, bool active)
    {
        Assert.Same(f.Data, plan.InstancePlan.Data);
        var module = plan.InstancePlan.Instances.Single(i => i.Id == "module.nullifier");
        var row = Assert.Single(plan.Coverage, c => c.SourceId == module.Id && c.EffectId == 8117);
        Assert.Equal(active ? EveOrdinaryEffectState.AppliedStatic : EveOrdinaryEffectState.InactiveState, row.State);
        Assert.Equal(active ? 1 : (int?)null, row.TargetCount); Assert.Null(row.Error);
        Assert.Same(f.Data.TypeDogma.Single(d => d.Record.Id == f.Type).Record, row.TypeDogmaSource);
        Assert.Same(f.Data.Effects.Single(e => e.Record.Id == 8117).Record, row.EffectSource);
        if (!active)
        {
            Assert.DoesNotContain(plan.Expansions, e => e.SourceId == module.Id && e.EffectId == 8117);
            return;
        }
        var expansion = Assert.Single(plan.Expansions, e => e.SourceId == module.Id && e.EffectId == 8117);
        var instances = typeof(EveDeclarativeEffectPlan).GetProperty("InstancePlan",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.Same(f.Plan, instances.GetValue(expansion)); Assert.Same(row.EffectSource, expansion.EffectSource);
        Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, expansion.State);
        Assert.Empty(expansion.SemanticBindings);
        var edge = Assert.Single(expansion.Edges);
        Assert.Equal(new EveDeclarativeEdge("module.nullifier.8117", module.Id, 3120, "ship", 1538,
            -1, false, 8117, "default"), edge);
        Assert.Null(edge.Formula);
    }

    internal static void CoverageRows(EveFitAnalysis reference, EveOrdinaryEffectResult actual)
    {
        Assert.Equal(reference.Coverage.Select(c => (c.SourceId, c.EffectId, c.Name, c.Status, c.MatchedTargets)),
            actual.Coverage.Select(c => (c.SourceId, c.EffectId, c.Name, Status(c.State), c.TargetCount)));
        Assert.Equal(reference.Coverage.Select(c => c.Reason), actual.Coverage.Select(Reason));
        foreach (var c in actual.Coverage)
        {
            Assert.Equal(c.EffectId, c.EffectSource.Id); Assert.Equal(c.TypeId, c.TypeDogmaSource.Id);
            Assert.NotEmpty(c.EffectSource.Sources); Assert.NotEmpty(c.TypeDogmaSource.Sources);
        }
        Assert.Equal(reference.SemanticBindings.Count, actual.SemanticBindings.Count);
    }

    internal static void Coverage(EveFitAnalysis reference, EveOrdinaryEffectResult actual)
    {
        CoverageRows(reference, actual);
        Assert.Equal(reference.Errors.Count, actual.StateDiagnostics.Count + actual.SkillDiagnostics.Count);
        for (var i = 0; i < actual.StateDiagnostics.Count; i++)
        {
            var old = reference.Errors[i]; var state = actual.StateDiagnostics[i];
            Assert.Equal(old.Code, state.Code); Assert.Equal(old.Message, state.Message);
            Assert.Equal(old.InstanceId, state.InstanceId); Assert.Null(old.Details); Assert.Null(state.Details);
            Assert.Equal("module." + state.InstanceId, state.Module.Id);
            Assert.NotEmpty(state.DogmaSource!.Sources);
        }
        for (var i = 0; i < actual.SkillDiagnostics.Count; i++)
        {
            var old = reference.Errors[actual.StateDiagnostics.Count + i]; var diagnostic = actual.SkillDiagnostics[i];
            Assert.Equal(old.Code, diagnostic.Code); Assert.Equal(old.Message, diagnostic.Message);
            Assert.Equal(old.InstanceId, diagnostic.InstanceId); Assert.NotNull(old.Details);
            Assert.Equal(old.Details.FieldPath, diagnostic.Details.FieldPath);
            Assert.Equal(old.Details.TypeId, diagnostic.Details.TypeId);
            Assert.Equal(old.Details.InstanceId, diagnostic.Details.InstanceId);
            Assert.Equal(old.Details.ResourceId, diagnostic.Details.ResourceId);
            StaticDataFixture.Bits(old.Details.Used, diagnostic.Details.Used);
            StaticDataFixture.Bits(old.Details.Limit, diagnostic.Details.Limit);
            Assert.Equal(old.Details.SkillTypeId, diagnostic.Details.SkillTypeId);
            Assert.Equal(old.Details.Dependencies, diagnostic.Details.Dependencies);
        }
        foreach (var c in actual.Coverage)
        {
            Assert.Equal(c.EffectId, c.EffectSource.Id); Assert.Equal(c.TypeId, c.TypeDogmaSource.Id);
            Assert.NotEmpty(c.EffectSource.Sources); Assert.NotEmpty(c.TypeDogmaSource.Sources);
        }
        Assert.Equal(reference.SemanticBindings.Count, actual.SemanticBindings.Count);
    }

    private static string? Reason(EveOrdinaryEffectCoverage c)
    {
        if (c.State == EveOrdinaryEffectState.ExternalSkillState)
            return "Trained level is an explicit pilot input; training progression is outside this projection.";
        if (c.EffectId == 8117 && c.CategoryId == 7 && c.State == EveOrdinaryEffectState.AppliedStatic)
            return "native-nullifier-input-v1";
        return c.Error?.Code;
    }

    private static string Status(EveOrdinaryEffectState state) => state switch
    {
        EveOrdinaryEffectState.ExternalSkillState => "external_skill_state",
        EveOrdinaryEffectState.InstallationMarker => "installation_marker",
        EveOrdinaryEffectState.InactiveState => "inactive_state",
        EveOrdinaryEffectState.OutsideStaticProjection => "outside_static_projection",
        EveOrdinaryEffectState.AppliedStatic => "applied_static",
        EveOrdinaryEffectState.ResolvedNoTargets => "resolved_no_targets",
        _ => "unsupported_static"
    };

    internal static void Sources(NullifierFixture f)
    {
        Assert.Equal(f.Files.Content.Count, f.Data.Files.Count);
        var lines = f.Files.Content.Where(p => p.Key.EndsWith(".jsonl", StringComparison.Ordinal))
            .ToDictionary(p => p.Key, p => StaticDataFixture.Lines(p.Value), StringComparer.Ordinal);
        var identities = f.Data.Files.ToDictionary(i => i.Path, StringComparer.Ordinal);
        foreach (var identity in identities.Values)
        {
            var raw = f.Files.Content[identity.Path]; Assert.Equal(raw.Length, identity.Bytes);
            Assert.Equal(StaticDataFixture.Hash(raw), identity.Sha256);
            Assert.Equal(StaticDataFixture.Blob(raw), identity.GitBlob);
        }
        Assert.Equal(lines.Values.Sum(v => v.Count), f.Data.Records.Sum(r => r.Sources.Count));
        foreach (var record in f.Data.Records)
            foreach (var source in record.Sources)
            {
                Assert.Equal(identities[source.File.Path], source.File);
                Assert.Equal(lines[source.File.Path][source.Line - 1], source.RawLine);
                Assert.Equal(record.Id, source.Raw.GetProperty("_key").GetInt32());
            }
    }

    private static void Instances(NullifierObservation reference, EveFitInstancePlan plan)
    {
        Assert.Equal(reference.Definitions.Keys.Order(), plan.Definitions.Select(d => d.Record.Id).Order());
        foreach (var d in plan.Definitions)
        {
            var expected = reference.Definitions[d.Record.Id];
            Assert.Equal(expected.Name, d.Name); Assert.Equal(expected.UnitId, d.UnitId);
            Assert.Equal(expected.Stackable, d.Stackable);
            StaticDataFixture.Bits(expected.DefaultValue, d.DefaultValue);
            Assert.Equal(expected.MinAttributeId, d.MinAttributeId);
            Assert.Equal(expected.MaxAttributeId, d.MaxAttributeId); Assert.NotEmpty(d.Record.Sources);
        }
        Assert.Equal(reference.Snapshot!.Graph.Items.Select(i => i.Id), plan.Instances.Select(i => i.Id));
        foreach (var expected in reference.Snapshot.Graph.Items)
        {
            var actual = plan.Instances.Single(i => i.Id == expected.Id);
            Assert.Equal(expected.TypeId, actual.TypeId); Assert.Equal(expected.GroupId, actual.GroupId);
            Assert.Equal(expected.CategoryId, actual.CategoryId); Assert.Equal(expected.OwnerId, actual.OwnerId);
            Assert.Equal(expected.ShipId, actual.ShipId); Assert.Equal(expected.LocationId, actual.LocationId);
            Assert.Equal(expected.OtherId, actual.OtherId); Assert.Equal(expected.Online, actual.Online);
            Assert.Equal(expected.Overheated, actual.Overheated);
            Assert.Equal(expected.RequiredSkills.OrderBy(p => p.Key), actual.RequiredSkills.OrderBy(p => p.Key));
            Assert.Equal(expected.Attributes.Keys.Order(), actual.Attributes.Keys.Order());
            foreach (var (id, value) in expected.Attributes)
            {
                StaticDataFixture.Bits(value.Value, actual.Attributes[id].Value);
                Assert.Equal(value.Origin, actual.Attributes[id].Origin);
                Assert.NotEmpty(actual.Attributes[id].Source.Sources);
            }
        }
    }
}
