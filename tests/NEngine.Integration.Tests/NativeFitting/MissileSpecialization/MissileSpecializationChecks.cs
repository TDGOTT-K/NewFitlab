using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

internal static class MissileSpecializationChecks
{
    internal static EveOrdinaryEffectPlan Complete(MissileSpecializationFixture fixture, FrozenQualification expected)
    {
        Assert.Null(expected.Rejection); Assert.Empty(expected.Analysis.Errors);
        Assert.True(expected.Analysis.StaticCoverageComplete);
        var snapshot = Assert.IsType<EveFittingGraphSnapshot>(expected.Snapshot);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        MissileSpecializationReference.Write(fixture.DirectoryPath, "native-application.json", result);
        Assert.Null(result.Error);
        var plan = Assert.IsType<EveOrdinaryEffectPlan>(result.Plan);
        Assert.Same(fixture.Plan, plan.InstancePlan);
        Coverage(fixture, expected.Analysis, result);
        Instances(fixture, snapshot);
        var keys = new List<string>();
        foreach (var batch in snapshot.EvaluationKeys.Chunk(256))
        {
            var query = Query(plan, batch.Select(FrozenFitReference.Root).ToArray());
            ReferenceProjection.Edges(snapshot, query); ReferenceProjection.Roots(expected, query);
            Assert.Equal(MissileSpecializationIdentity.Selection(query), query.SelectionSha256);
            Assert.Equal(MissileSpecializationIdentity.Graph(query, snapshot), query.GraphSha256);
            Explain(query, expected); keys.AddRange(batch);
        }
        Assert.Equal(snapshot.EvaluationKeys, keys);
        var applied = plan.Coverage.Where(row => row.State is EveOrdinaryEffectState.AppliedStatic
            or EveOrdinaryEffectState.ResolvedNoTargets).Select(row => (row.SourceId, row.EffectId));
        Assert.Equal(applied, plan.Expansions.Where(e => e.EffectId is not (16 or 763))
            .Select(e => (e.SourceId, e.EffectId)));
        var resources = plan.Expansions.Where(e => e.EffectId == 16).ToArray();
        Assert.Equal(fixture.Plan.Instances.Where(i => i.CategoryId == 7 && i.Online).Select(i => i.Id),
            resources.Select(e => e.SourceId));
        var suffix = plan.Expansions.SkipWhile(e => e.EffectId != 16).ToArray();
        Assert.All(suffix, expansion => Assert.Contains(expansion.EffectId, new[] { 16, 763 }));
        Assert.Equal(resources, suffix.Take(resources.Length));
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Resources);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.ActivationApplicability);
        return plan;
    }

    internal static AdmittedEveNativeQuery Query(EveOrdinaryEffectPlan plan, StaticAttributeQuery[] roots)
    {
        var compiled = EveNativeGraphAdmission.CompileExpanded(plan.InstancePlan, plan.InstancePlan.Data,
            plan.Expansions, roots);
        Assert.Null(compiled.Error);
        var query = Assert.IsType<AdmittedEveNativeQuery>(compiled.Query);
        Assert.Same(plan.InstancePlan, query.InstancePlan);
        for (var i = 0; i < plan.Expansions.Count; i++) Assert.Same(plan.Expansions[i], query.Expansions[i]);
        return query;
    }

    internal static void Specialization(MissileSpecializationFixture fixture, EveOrdinaryEffectPlan plan,
        FrozenQualification expected, int skill, int targets)
    {
        var source = "skill." + skill;
        var expansion = Assert.Single(plan.Expansions, e => e.SourceId == source && e.EffectId == 1851);
        Assert.Equal(targets == 0 ? EveDeclarativeEffectState.ResolvedNoTargets
            : EveDeclarativeEffectState.ResolvedTargets, expansion.State);
        Assert.Empty(expansion.SemanticBindings);
        Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == 1851).Record, expansion.EffectSource);
        Assert.Equal(fixture.Plan.InputSha256, expansion.InputSha256);
        Assert.Equal(fixture.Data.Binding, expansion.Binding);
        Assert.Equal(fixture.Data.SubsetSha256, expansion.SubsetSha256);
        Assert.Equal(fixture.Data.SourceManifestSha256, expansion.SourceManifestSha256);
        var edges = expected.Snapshot!.Graph.Modifiers.Where(e => e.EffectId == 1851 && e.SourceId == source);
        Assert.Equal(edges.Select(e => e.Id), expansion.Edges.Select(e => e.Id));
        Assert.Equal(targets, expansion.Edges.Count);
        Assert.Equal(expansion.Edges.Select(e => e.TargetId).Order(StringComparer.Ordinal),
            expansion.Edges.Select(e => e.TargetId));
        foreach (var edge in expansion.Edges)
        {
            Assert.Equal(source + ".1851." + edge.TargetId, edge.Id);
            Assert.Equal(source, edge.SourceId); Assert.Equal(293, edge.SourceAttribute);
            Assert.Equal(51, edge.TargetAttribute); Assert.Equal(6, edge.Operation);
            Assert.False(edge.PenaltyEligible); Assert.Equal("default", edge.PenaltyGroup);
            Assert.Equal(1851, edge.EffectId); Assert.Null(edge.Formula);
            var target = fixture.Plan.Instances.Single(i => i.Id == edge.TargetId);
            var skillInstance = fixture.Plan.Instances.Single(i => i.Id == source);
            Assert.Equal(7, target.CategoryId); Assert.Equal(skillInstance.OwnerId, target.OwnerId);
            Assert.Contains(skill, target.RequiredSkills.Keys);
        }
        var coverage = Assert.Single(plan.Coverage, c => c.SourceId == source && c.EffectId == 1851);
        Assert.Equal(targets, coverage.TargetCount); Assert.Null(coverage.Error);
        Assert.Throws<NotSupportedException>(() => ((IList<EveDeclarativeEdge>)expansion.Edges).Clear());
        var declaration = EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, source, 1851);
        Assert.Null(declaration.Error);
        Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, declaration.Expansion!.State);
        Assert.Empty(declaration.Expansion.Edges);
        var explicitGraph = EveNativeGraphAdmission.Compile(fixture.Plan, fixture.Data,
            [new(source, 1851)], [new(source, 293)]);
        Assert.Null(explicitGraph.Query);
        Assert.Equal(EveNativeGraphFailure.RequiresAdapter, explicitGraph.Error!.Category);
    }

    internal static void Coverage(MissileSpecializationFixture fixture, EveFitAnalysis expected,
        EveOrdinaryEffectResult result)
    {
        Assert.Equal(expected.Coverage.Count, result.Coverage.Count);
        Assert.Equal(expected.Coverage.Select(c => (c.SourceId, c.EffectId, c.Name)),
            result.Coverage.Select(c => (c.SourceId, c.EffectId, c.Name)));
        for (var index = 0; index < result.Coverage.Count; index++)
        {
            var actual = result.Coverage[index]; var publicRow = expected.Coverage[index];
            var instance = fixture.Plan.Instances[actual.InstanceOrdinal];
            var dogma = fixture.Data.TypeDogma.Single(t => t.Record.Id == instance.TypeId);
            var reference = dogma.Effects[actual.EffectOrdinal];
            var effect = fixture.Data.Effects.Single(e => e.Record.Id == actual.EffectId);
            Assert.Equal(instance.Id, actual.SourceId); Assert.Equal(instance.TypeId, actual.TypeId);
            Assert.Equal(instance.GroupId, actual.GroupId); Assert.Equal(instance.CategoryId, actual.CategoryId);
            Assert.Equal(instance.Online, actual.Online); Assert.Equal(instance.Overheated, actual.Overheated);
            Assert.Equal(effect.CategoryId, actual.EffectCategoryId);
            Assert.Equal(reference.IsDefault, actual.IsDefault);
            Assert.Equal(reference.EffectId, actual.EffectId);
            Assert.Same(dogma.Record, actual.TypeDogmaSource); Assert.Same(effect.Record, actual.EffectSource);
            Assert.Equal(State(publicRow.Status), actual.State);
            Assert.Equal(publicRow.MatchedTargets, actual.TargetCount);
            Sources(fixture, actual.TypeDogmaSource); Sources(fixture, actual.EffectSource);
        }
    }

    internal static void Sources(MissileSpecializationFixture fixture, EveStaticRecord record)
    {
        Assert.NotEmpty(record.Sources);
        foreach (var source in record.Sources)
        {
            var bytes = fixture.Files.Content[source.File.Path];
            Assert.Equal(StaticDataFixture.Hash(bytes), source.File.Sha256);
            Assert.Equal(StaticDataFixture.Blob(bytes), source.File.GitBlob);
            Assert.Equal(bytes.Length, source.File.Bytes);
            Assert.Equal(StaticDataFixture.Lines(bytes)[source.Line - 1], source.RawLine);
            using var row = JsonDocument.Parse(source.RawLine);
            Assert.Equal(record.Id, row.RootElement.GetProperty("_key").GetInt32());
            Assert.True(JsonElement.DeepEquals(row.RootElement, source.Raw));
        }
    }

    private static EveOrdinaryEffectState State(string state) => state switch
    {
        "external_skill_state" => EveOrdinaryEffectState.ExternalSkillState,
        "installation_marker" => EveOrdinaryEffectState.InstallationMarker,
        "inactive_state" => EveOrdinaryEffectState.InactiveState,
        "outside_static_projection" => EveOrdinaryEffectState.OutsideStaticProjection,
        "applied_static" => EveOrdinaryEffectState.AppliedStatic,
        "resolved_no_targets" => EveOrdinaryEffectState.ResolvedNoTargets,
        "unsupported_static" => EveOrdinaryEffectState.Unsupported,
        _ => throw new InvalidOperationException(state)
    };

    private static void Instances(MissileSpecializationFixture fixture, EveFittingGraphSnapshot expected)
    {
        var definitions = EveDogmaAttributes.Load(fixture.Store);
        Assert.Equal(definitions.Keys.Order(), fixture.Plan.Definitions.Select(d => d.Record.Id).Order());
        foreach (var actual in fixture.Plan.Definitions)
        {
            var raw = definitions[actual.Record.Id];
            Assert.Equal(raw.Name, actual.Name); Assert.Equal(raw.UnitId, actual.UnitId);
            Assert.Equal(raw.Stackable, actual.Stackable);
            StaticDataFixture.Bits(raw.DefaultValue, actual.DefaultValue);
            Assert.Equal(raw.MinAttributeId, actual.MinAttributeId);
            Assert.Equal(raw.MaxAttributeId, actual.MaxAttributeId);
            Sources(fixture, actual.Record);
        }
        Assert.Equal(expected.Graph.Items.Select(i => i.Id), fixture.Plan.Instances.Select(i => i.Id));
        foreach (var raw in expected.Graph.Items)
        {
            var actual = fixture.Plan.Instances.Single(i => i.Id == raw.Id);
            Assert.Equal(raw.TypeId, actual.TypeId); Assert.Equal(raw.GroupId, actual.GroupId);
            Assert.Equal(raw.CategoryId, actual.CategoryId); Assert.Equal(raw.OwnerId, actual.OwnerId);
            Assert.Equal(raw.ShipId, actual.ShipId); Assert.Equal(raw.LocationId, actual.LocationId);
            Assert.Equal(raw.OtherId, actual.OtherId); Assert.Equal(raw.Online, actual.Online);
            Assert.Equal(raw.Overheated, actual.Overheated);
            Assert.Equal(raw.RequiredSkills.OrderBy(p => p.Key), actual.RequiredSkills.OrderBy(p => p.Key));
            Assert.Equal(raw.Attributes.Keys.Order(), actual.Attributes.Keys.Order());
            foreach (var (id, value) in raw.Attributes)
            {
                StaticDataFixture.Bits(value.Value, actual.Attributes[id].Value);
                Assert.Equal(value.Origin, actual.Attributes[id].Origin);
                Sources(fixture, actual.Attributes[id].Source);
            }
        }
    }

    internal static void Explain(AdmittedEveNativeQuery query, FrozenQualification expected)
    {
        var explanation = query.ExplainInitialEvaluation();
        Assert.Same(query, explanation.Query);
        var evaluation = query.Evaluate();
        Assert.Equal(evaluation.Results.Select(r => (r.ValueBits, r.Status, r.Fault)),
            explanation.Evaluation.Results.Select(r => (r.ValueBits, r.Status, r.Fault)));
        var edges = query.Expansions.SelectMany(e => e.Edges).ToDictionary(e => e.Id);
        foreach (var action in explanation.Events.Where(e => e.Modifier is not null))
        {
            var source = action.Modifier!;
            Assert.Same(edges[source.Edge.Id], source.Edge);
            Assert.Same(query.Expansions[source.SelectionIndex].EffectSource, source.EffectSource);
        }
        foreach (var action in explanation.Events.Where(e => e.Modifier?.Edge.EffectId == 1851
            && e.ReplayEvent.Kind == AttributeReplayKind.Source))
        {
            var edge = action.Modifier!.Edge;
            var publicEdge = expected.Snapshot!.Graph.Modifiers.Single(e => e.Id == edge.Id);
            var key = publicEdge.SourceId + "/" + publicEdge.SourceAttribute;
            StaticDataFixture.Bits(expected.BaseTraces![key].Value, action.ReplayEvent.Result);
            Assert.Equal(new AttributeKey(publicEdge.SourceId, publicEdge.SourceAttribute), action.RelatedKey);
        }
    }
}
