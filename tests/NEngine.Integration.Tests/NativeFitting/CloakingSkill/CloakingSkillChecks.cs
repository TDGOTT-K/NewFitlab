using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CloakingSkill;

internal static class CloakingSkillChecks
{
    internal static (PublicOutcome Reference, EveOrdinaryEffectPlan Application, AdmittedEveNativeQuery Query)
        Compare(CloakingSkillFixture f)
    {
        f.Admit(); Sources(f); var raw = new CloakingSkillReference(f); var reference = raw.Observe();
        Assert.Null(reference.Rejection); var snapshot = Assert.IsType<EveFittingGraphSnapshot>(reference.Snapshot);
        var result = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        CloakingSkillReference.Save(f.Output, "application.json", result, f.Data);
        Assert.Null(result.Error); var plan = Assert.IsType<EveOrdinaryEffectPlan>(result.Plan);
        Assert.Same(f.Plan, plan.InstancePlan); Assert.Equal(f.Plan.InputSha256, plan.InputSha256);
        Assert.Equal(f.Data.Binding, plan.Binding); Assert.Equal(f.Data.SubsetSha256, plan.SubsetSha256);
        Assert.Equal(f.Data.SourceManifestSha256, plan.SourceManifestSha256);
        foreach (var expansion in plan.Expansions)
        {
            Assert.Equal(f.Plan.InputSha256, expansion.InputSha256);
            Assert.Equal(f.Data.Binding, expansion.Binding); Assert.Equal(f.Data.SubsetSha256, expansion.SubsetSha256);
            Assert.Equal(f.Data.SourceManifestSha256, expansion.SourceManifestSha256);
            Assert.Same(f.Data.Effects.Single(e => e.Record.Id == expansion.EffectId).Record, expansion.EffectSource);
        }
        var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, plan.Expansions,
            snapshot.EvaluationKeys.Select(FrozenFitReference.Root).ToArray());
        Assert.Null(admitted.Error); var query = Assert.IsType<AdmittedEveNativeQuery>(admitted.Query);
        Instances(raw, snapshot, f.Plan); Coverage(reference.Analysis, result);
        ReferenceProjection.Edges(snapshot, query); Roots(reference, query, query.Evaluate());
        CloakingSkillIdentity.Graph(f.Plan, query);
        var explanation = query.ExplainInitialEvaluation();
        Assert.Same(query, explanation.Query); Roots(reference, query, explanation.Evaluation);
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
        CloakingSkillReference.Save(f.Output, "native-evaluation.json", query.Evaluate(), f.Data);
        CloakingSkillReference.Save(f.Output, "native-explanation.json", explanation, f.Data);
        return (reference, plan, query);
    }

    internal static void Roots(PublicOutcome reference, AdmittedEveNativeQuery query,
        EveNativeQueryEvaluation actual)
    {
        Assert.Equal(-1, actual.FirstFaultIndex); Assert.Equal(-1, actual.UnsupportedQueryIndex);
        Assert.Equal(query.Queries.Count, actual.Results.Count);
        Assert.Equal(Enumerable.Range(0, query.Queries.Count), actual.CompletedRootIndices);
        for (var i = 0; i < actual.Results.Count; i++)
        {
            var value = actual.Results[i]; var root = query.Queries[i];
            var expected = reference.Traces![root.ItemId + "/" + root.AttributeId];
            Assert.Equal(i, value.RequestIndex); Assert.Equal(root, value.Query);
            Assert.Equal(StaticQueryStatus.Success, value.Status);
            Assert.Equal(NEngine.Kernel.Attributes.AttributeFault.None, value.Fault);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Value), value.ValueBits);
            Assert.Equal(expected.Origin, value.Origin); Assert.Equal(expected.Name, value.Definition!.Name);
            Assert.Equal(expected.UnitId, value.Definition.UnitId);
        }
    }

    internal static void Sources(CloakingSkillFixture f)
    {
        Assert.Equal(31, f.Data.Files.Count);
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

    internal static void Coverage(EveFitAnalysis reference, EveOrdinaryEffectResult actual)
    {
        Assert.Equal(reference.Coverage.Select(c => (c.SourceId, c.EffectId, c.Name, c.Status, c.MatchedTargets)),
            actual.Coverage.Select(c => (c.SourceId, c.EffectId, c.Name, Status(c.State), c.TargetCount)));
        Assert.Equal(reference.Coverage.Select(c => c.Reason), actual.Coverage.Select(Reason));
        Assert.Equal(reference.Errors.Count, actual.SkillDiagnostics.Count);
        for (var i = 0; i < reference.Errors.Count; i++)
        {
            var expected = reference.Errors[i]; var diagnostic = actual.SkillDiagnostics[i];
            Assert.Equal(expected.Code, diagnostic.Code); Assert.Equal(expected.Message, diagnostic.Message);
            Assert.Equal(expected.InstanceId, diagnostic.InstanceId); Assert.NotNull(expected.Details);
            var details = diagnostic.Details;
            Assert.Equal(expected.Details.FieldPath, details.FieldPath);
            Assert.Equal(expected.Details.TypeId, details.TypeId);
            Assert.Equal(expected.Details.InstanceId, details.InstanceId);
            Assert.Equal(expected.Details.ResourceId, details.ResourceId);
            StaticDataFixture.Bits(expected.Details.Used, details.Used);
            StaticDataFixture.Bits(expected.Details.Limit, details.Limit);
            Assert.Equal(expected.Details.SkillTypeId, details.SkillTypeId);
            Assert.Equal(expected.Details.Dependencies, details.Dependencies);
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
        // Frozen EveFitting:639; a scope description of successful empty848, not an Analysis.Errors entry.
        if (c.EffectId == 848 && c.TypeId == 11579 && c.CategoryId == 16
            && c.State is EveOrdinaryEffectState.AppliedStatic or EveOrdinaryEffectState.ResolvedNoTargets
            && (!c.EffectSource.Raw.TryGetProperty("modifierInfo", out var modifiers)
                || modifiers.GetArrayLength() == 0))
            return "Cloaking skill targeting-delay attribute only; no invisibility or decloak runtime.";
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

    private static void Instances(CloakingSkillReference raw, EveFittingGraphSnapshot snapshot,
        EveFitInstancePlan plan)
    {
        Assert.Equal(raw.Definitions.Keys.Order(), plan.Definitions.Select(d => d.Record.Id).Order());
        foreach (var d in plan.Definitions)
        {
            var expected = raw.Definitions[d.Record.Id];
            Assert.Equal(expected.Name, d.Name); Assert.Equal(expected.UnitId, d.UnitId);
            Assert.Equal(expected.Stackable, d.Stackable);
            StaticDataFixture.Bits(expected.DefaultValue, d.DefaultValue);
            Assert.Equal(expected.MinAttributeId, d.MinAttributeId);
            Assert.Equal(expected.MaxAttributeId, d.MaxAttributeId); Assert.NotEmpty(d.Record.Sources);
        }
        Assert.Equal(snapshot.Graph.Items.Select(i => i.Id), plan.Instances.Select(i => i.Id));
        foreach (var expected in snapshot.Graph.Items)
        {
            var item = plan.Instances.Single(i => i.Id == expected.Id);
            Assert.Equal(expected.TypeId, item.TypeId); Assert.Equal(expected.GroupId, item.GroupId);
            Assert.Equal(expected.CategoryId, item.CategoryId); Assert.Equal(expected.OwnerId, item.OwnerId);
            Assert.Equal(expected.ShipId, item.ShipId); Assert.Equal(expected.LocationId, item.LocationId);
            Assert.Equal(expected.OtherId, item.OtherId); Assert.Equal(expected.Online, item.Online);
            Assert.Equal(expected.Overheated, item.Overheated);
            Assert.Equal(expected.RequiredSkills.OrderBy(p => p.Key), item.RequiredSkills.OrderBy(p => p.Key));
            Assert.Equal(expected.Attributes.Keys.Order(), item.Attributes.Keys.Order());
            foreach (var (id, value) in expected.Attributes)
            {
                StaticDataFixture.Bits(value.Value, item.Attributes[id].Value);
                Assert.Equal(value.Origin, item.Attributes[id].Origin);
                Assert.NotEmpty(item.Attributes[id].Source.Sources);
            }
        }
    }

    internal static EveDeclarativeEffectPlan Cloak(EveOrdinaryEffectPlan plan)
        => Assert.Single(plan.Expansions, e => e.SourceId == "skill.11579" && e.EffectId == 848);

    internal static void CloakEdges(EveDeclarativeEffectPlan expansion, params string[] targets)
    {
        Assert.Equal(targets, expansion.Edges.Select(e => e.TargetId));
        Assert.Equal(targets.Length == 0 ? EveDeclarativeEffectState.ResolvedNoTargets
            : EveDeclarativeEffectState.ResolvedTargets, expansion.State);
        Assert.Equal(848, expansion.EffectSource.Id); Assert.NotEmpty(expansion.EffectSource.Sources);
        foreach (var e in expansion.Edges)
        {
            Assert.Equal("skill.11579.848." + e.TargetId, e.Id); Assert.Equal("skill.11579", e.SourceId);
            Assert.Equal(619, e.SourceAttribute); Assert.Equal(560, e.TargetAttribute); Assert.Equal(6, e.Operation);
            Assert.False(e.PenaltyEligible); Assert.Equal("default", e.PenaltyGroup); Assert.Null(e.Formula);
        }
    }
}
