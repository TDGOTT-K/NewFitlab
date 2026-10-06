using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.LocalSensorBoost;

internal static class LocalSensorComparisons
{
    internal static (EveFitObservation Reference, EveOrdinaryEffectResult Actual,
        EveOrdinaryEffectPlan? Plan, AdmittedEveNativeQuery[] Queries)
        Run(LocalSensorFixture f)
    {
        f.Admit(); var reference = f.Observe(); Assert.Null(reference.Failure);
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        Assert.Equal(reference.Analysis.Coverage.Select(c => c.EffectId), actual.Coverage.Select(c => c.EffectId));
        Assert.Equal(reference.Analysis.Coverage.Select(c => c.Status), actual.Coverage.Select(Status));
        Assert.Equal(reference.Analysis.Errors.Count, actual.SkillDiagnostics.Count);
        var row = Assert.Single(actual.Coverage, c => c.EffectId == 2670);
        if (f.Request["items"]![0]!["active"]!.GetValue<bool>())
        {
            Assert.Null(actual.Error); var plan = Assert.IsType<EveOrdinaryEffectPlan>(actual.Plan);
            var expansion = Assert.Single(plan.Expansions, e => e.EffectId == 2670);
            Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, expansion.State);
            Assert.Equal(6, expansion.Edges.Count); Assert.Equal(6, row.TargetCount);
            var mappings = new[] { (566, 564), (309, 76), (1027, 211), (1029, 210), (1030, 208), (1028, 209) };
            for (var i = 0; i < mappings.Length; i++)
            {
                var edge = expansion.Edges[i]; Assert.Equal(mappings[i].Item1, edge.SourceAttribute);
                Assert.Equal(mappings[i].Item2, edge.TargetAttribute); Assert.Equal(6, edge.Operation);
                Assert.True(edge.PenaltyEligible); Assert.Null(edge.Formula);
                Assert.Equal("sensor.2670." + i + ".ship", edge.Id);
            }
            var roots = reference.Snapshot!.EvaluationKeys.Select(FrozenFitReference.Root).ToArray();
            var queries = roots.Chunk(256).Select(batch =>
            {
                var graph = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, plan.Expansions, batch);
                Assert.Null(graph.Error); var query = Assert.IsType<AdmittedEveNativeQuery>(graph.Query);
                AssertBits(reference, query); return query;
            }).ToArray();
            return (reference, actual, plan, queries);
        }
        Assert.Null(actual.Error); Assert.Null(actual.Plan); Assert.Equal(EveOrdinaryEffectState.InactiveState, row.State);
        Assert.Null(row.TargetCount); return (reference, actual, null, []);
    }

    private static void AssertBits(EveFitObservation reference, AdmittedEveNativeQuery query)
    {
        var evaluation = query.Evaluate(); Assert.Equal(-1, evaluation.FirstFaultIndex);
        Assert.Equal(query.Queries.Count, evaluation.Results.Count);
        for (var i = 0; i < evaluation.Results.Count; i++)
        {
            var value = evaluation.Results[i]; var expected = reference.Traces![query.Queries[i].ItemId + "/" +
                query.Queries[i].AttributeId];
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Value), value.ValueBits);
            Assert.Equal(expected.Origin, value.Origin); Assert.Equal(expected.Name, value.Definition!.Name);
            Assert.Equal(expected.UnitId, value.Definition.UnitId);
        }
    }
    private static string Status(EveOrdinaryEffectCoverage c) => c.State switch
    {
        EveOrdinaryEffectState.InactiveState => "inactive_state", EveOrdinaryEffectState.AppliedStatic => "applied_static",
        EveOrdinaryEffectState.ResolvedTargets => "applied_static", _ => c.Error?.Code ?? "unsupported_static"
    };
    internal static void AssertSources(EveFitInstancePlan plan)
    {
        foreach (var item in plan.Instances) foreach (var value in item.Attributes.Values) Assert.NotEmpty(value.Source.Sources);
        foreach (var definition in plan.Definitions) Assert.NotEmpty(definition.Record.Sources);
    }
}
