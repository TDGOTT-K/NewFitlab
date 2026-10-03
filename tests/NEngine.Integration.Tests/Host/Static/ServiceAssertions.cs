using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static;

internal static class ServiceAssertions
{
    internal static EveNativeStaticResult Check(EveNativeStaticService service, byte[] bytes,
        IReadOnlyList<EveNativeEffectSelection> selections, IReadOnlyList<StaticAttributeQuery> roots,
        SdeStore? store = null)
    {
        var actual = service.Evaluate(bytes, selections, roots);
        var instance = EveFitInstanceAdmission.Compile(bytes, service.Data);
        Assert.Equal(instance.Error, actual.InstanceAdmission.Error);
        if (!instance.Succeeded)
        {
            Assert.Equal(EveNativeStaticState.InstanceRejected, actual.State);
            Assert.Null(actual.InstanceAdmission.Plan);
            Assert.Null(actual.GraphAdmission); Assert.Null(actual.Evaluation);
            return actual;
        }
        Plan(instance.Plan!, actual.InstanceAdmission.Plan!);
        var graph = EveNativeGraphAdmission.Compile(instance.Plan!, service.Data, selections, roots);
        var received = Assert.IsType<EveNativeGraphAdmissionResult>(actual.GraphAdmission);
        Assert.Equal(graph.Error, received.Error);
        Bindings(graph.SemanticBindings, received.SemanticBindings);
        if (!graph.Succeeded)
        {
            Assert.Equal(EveNativeStaticState.GraphRejected, actual.State);
            Assert.Null(received.Query); Assert.Null(actual.Evaluation); return actual;
        }
        Assert.Equal(EveNativeStaticState.Evaluated, actual.State);
        var query = Assert.IsType<AdmittedEveNativeQuery>(received.Query);
        Assert.Same(actual.InstanceAdmission.Plan, query.InstancePlan);
        Assert.Same(query.SemanticBindings, received.SemanticBindings);
        Query(graph.Query!, query);
        var evaluation = Assert.IsType<EveNativeQueryEvaluation>(actual.Evaluation);
        Evaluation(graph.Query!.Evaluate(), evaluation);
        foreach (var value in evaluation.Results)
        {
            Assert.Same(query.Queries[value.RequestIndex], value.Query);
            Assert.Same(service.Data.Attributes.FirstOrDefault(d => d.Record.Id == value.Query.AttributeId),
                value.Definition);
            Assert.Same(query.InstancePlan.Instances.FirstOrDefault(i => i.Id == value.Query.ItemId), value.Item);
            foreach (var edge in value.Modifiers)
            {
                Assert.Same(query.Selections[edge.SelectionIndex], edge.Selection);
                var expansion = query.Expansions[edge.SelectionIndex];
                Assert.Same(expansion.EffectSource, edge.EffectSource);
                Assert.Contains(expansion.Edges, e => ReferenceEquals(e, edge.Edge));
            }
        }
        if (store is not null)
        {
            var frozen = NativeGraphOracle.Assemble(query.InstancePlan, store, selections);
            FrozenGraph(query, frozen.Graph, frozen.Bindings);
            FrozenValues(evaluation, frozen.Graph);
        }
        return actual;
    }

    internal static void Plan(EveFitInstancePlan expected, EveFitInstancePlan actual)
    {
        Assert.Same(expected.Data, actual.Data); Assert.Same(actual.Data.Binding, actual.Binding);
        Assert.Same(actual.Data.Attributes, actual.Definitions);
        Assert.Equal(expected.InputSha256, actual.InputSha256); Assert.Equal(expected.Binding, actual.Binding);
        Assert.Equal(expected.SubsetSha256, actual.SubsetSha256);
        Assert.Equal(expected.SourceManifestSha256, actual.SourceManifestSha256);
        Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Notes, actual.Notes); Assert.Equal(expected.FolderId, actual.FolderId);
        Assert.Equal(expected.Tags, actual.Tags); Assert.Equal(expected.DeclaredStates, actual.DeclaredStates);
        Assert.Equal(expected.Diagnostics, actual.Diagnostics);
        Assert.Equal(EveFitPendingStatus.Pending, actual.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, actual.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, actual.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, actual.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, actual.Resources);
        Assert.Equal(expected.Instances.Count, actual.Instances.Count);
        for (var i = 0; i < expected.Instances.Count; i++) Item(expected.Instances[i], actual.Instances[i]);
    }

    private static void Item(EveFitInstance expected, EveFitInstance actual)
    {
        Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.TypeId, actual.TypeId);
        Assert.Equal(expected.GroupId, actual.GroupId); Assert.Equal(expected.CategoryId, actual.CategoryId);
        Assert.Equal(expected.OwnerId, actual.OwnerId); Assert.Equal(expected.ShipId, actual.ShipId);
        Assert.Equal(expected.LocationId, actual.LocationId); Assert.Equal(expected.OtherId, actual.OtherId);
        Assert.Equal(expected.Online, actual.Online); Assert.Equal(expected.Overheated, actual.Overheated);
        Assert.Same(expected.TypeSource, actual.TypeSource);
        Assert.Equal(expected.RequiredSkills.ToArray(), actual.RequiredSkills.ToArray());
        Assert.Equal(expected.Attributes.Keys, actual.Attributes.Keys);
        foreach (var (id, value) in expected.Attributes)
        {
            StaticDataFixture.Bits(value.Value, actual.Attributes[id].Value);
            Assert.Equal(value.Origin, actual.Attributes[id].Origin);
            Assert.Same(value.Source, actual.Attributes[id].Source);
        }
    }

    private static void Query(AdmittedEveNativeQuery expected, AdmittedEveNativeQuery actual)
    {
        Assert.Equal(expected.RuleVersion, actual.RuleVersion); Assert.Equal(expected.Binding, actual.Binding);
        Assert.Equal(expected.InputSha256, actual.InputSha256);
        Assert.Equal(expected.SubsetSha256, actual.SubsetSha256);
        Assert.Equal(expected.SourceManifestSha256, actual.SourceManifestSha256);
        Assert.Equal(expected.SelectionSha256, actual.SelectionSha256);
        Assert.Equal(expected.GraphSha256, actual.GraphSha256);
        Assert.Equal(expected.Selections, actual.Selections); Assert.Equal(expected.Queries, actual.Queries);
        Bindings(expected.SemanticBindings, actual.SemanticBindings);
        Assert.Equal(expected.Expansions.Count, actual.Expansions.Count);
        for (var i = 0; i < expected.Expansions.Count; i++)
        {
            var e = expected.Expansions[i]; var a = actual.Expansions[i];
            Assert.Equal(e.InputSha256, a.InputSha256); Assert.Equal(e.Binding, a.Binding);
            Assert.Equal(e.SubsetSha256, a.SubsetSha256);
            Assert.Equal(e.SourceManifestSha256, a.SourceManifestSha256);
            Assert.Equal(e.SourceId, a.SourceId); Assert.Equal(e.EffectId, a.EffectId);
            Assert.Equal(e.State, a.State); Assert.Same(e.EffectSource, a.EffectSource);
            Assert.Equal(e.Edges, a.Edges);
        }
    }

    internal static void Bindings(IReadOnlyList<EveDeclarativeSemanticBinding> expected,
        IReadOnlyList<EveDeclarativeSemanticBinding> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            var e = expected[i]; var a = actual[i];
            Assert.Equal(e.SourceId, a.SourceId); Assert.Equal(e.EffectId, a.EffectId);
            Assert.Equal(e.ModifierIndex, a.ModifierIndex); Assert.Equal(e.TargetAttribute, a.TargetAttribute);
            Assert.Equal(e.BindingState, a.BindingState); Assert.Equal(e.ConsumerState, a.ConsumerState);
            Assert.Equal(e.ExecutionState, a.ExecutionState); Assert.Equal(e.RuleVersion, a.RuleVersion);
            Assert.Equal(e.TargetIds, a.TargetIds);
        }
    }

    internal static void Evaluation(EveNativeQueryEvaluation expected, EveNativeQueryEvaluation actual)
    {
        Assert.Equal(expected.FirstFaultIndex, actual.FirstFaultIndex);
        Assert.Equal(expected.UnsupportedQueryIndex, actual.UnsupportedQueryIndex);
        Assert.Equal(expected.CompletedRootIndices, actual.CompletedRootIndices);
        Assert.Equal(expected.Results.Count, actual.Results.Count);
        for (var i = 0; i < expected.Results.Count; i++)
        {
            var e = expected.Results[i]; var a = actual.Results[i];
            Assert.Equal(e.RequestIndex, a.RequestIndex); Assert.Equal(e.Query, a.Query);
            Assert.Equal(e.Status, a.Status); Assert.Equal(e.Fault, a.Fault);
            Assert.Equal(e.Location, a.Location); Assert.Equal(e.Origin, a.Origin);
            Assert.Equal(e.ValueBits, a.ValueBits); StaticDataFixture.Bits(e.Value, a.Value);
            Assert.Same(e.Definition, a.Definition);
            Assert.Equal(e.Item is null, a.Item is null);
            if (e.Item is not null) Item(e.Item, a.Item!);
            Assert.Equal(e.Modifiers.Count, a.Modifiers.Count);
            for (var n = 0; n < e.Modifiers.Count; n++)
            {
                var es = e.Modifiers[n]; var source = a.Modifiers[n];
                Assert.Equal(es.SelectionIndex, source.SelectionIndex);
                Assert.Equal(es.Selection, source.Selection); Assert.Equal(es.Edge, source.Edge);
                Assert.Same(es.EffectSource, source.EffectSource);
            }
        }
    }

    // Evaluate the SERVICE's returned values against an independently assembled frozen graph.
    private static void FrozenValues(EveNativeQueryEvaluation evaluation, DogmaGraph graph)
    {
        var evaluator = new DogmaEvaluator(graph);
        var completed = new List<int>(); var firstFault = -1; var stopped = false;
        for (var index = 0; index < evaluation.Results.Count; index++)
        {
            var value = evaluation.Results[index];
            Assert.Equal(index, value.RequestIndex);
            if (value.Status is StaticQueryStatus.UnknownItem or StaticQueryStatus.UnknownAttribute
                or StaticQueryStatus.DefaultNotAllowed
                || value.Status == StaticQueryStatus.MissingValue && value.Fault == AttributeFault.None)
            { Assert.Null(value.Value); Assert.Null(value.ValueBits); continue; }
            if (value.Status is StaticQueryStatus.UnsupportedCycle or StaticQueryStatus.UnsupportedQueryDepth)
            {
                Assert.Equal(AttributeFault.None, value.Fault); Assert.Null(value.ValueBits);
                Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(() =>
                    new DogmaEvaluator(graph).Evaluate(value.Query.ItemId, value.Query.AttributeId)).Code);
                stopped = true; continue;
            }
            if (stopped)
            { Assert.Equal(StaticQueryStatus.NotEvaluated, value.Status); Assert.Null(value.ValueBits); continue; }
            try
            {
                var trace = evaluator.Evaluate(value.Query.ItemId, value.Query.AttributeId);
                Assert.Equal(StaticQueryStatus.Success, value.Status);
                Assert.Equal(BitConverter.DoubleToInt64Bits(trace.Value), value.ValueBits);
                Assert.Equal(trace.Origin, value.Origin); Assert.Equal(trace.Name, value.Definition!.Name);
                Assert.Equal(trace.UnitId, value.Definition.UnitId); completed.Add(value.RequestIndex);
            }
            catch (EngineException ex)
            {
                var code = value.Fault switch
                {
                    AttributeFault.DefaultMissing => "DOGMA_DEFAULT_MISSING",
                    AttributeFault.DivideByZero => "DOGMA_DIVIDE_BY_ZERO",
                    AttributeFault.AssignmentConflict => "DOGMA_ASSIGNMENT_CONFLICT",
                    AttributeFault.NonFinite => "NON_FINITE",
                    AttributeFault.BoundRange => "DOGMA_BOUND_RANGE",
                    _ => throw new InvalidOperationException(value.Fault.ToString()),
                };
                Assert.Equal(code, ex.Code); Assert.Null(value.ValueBits);
                Assert.Equal(value.Fault == AttributeFault.DefaultMissing ? StaticQueryStatus.MissingValue
                    : StaticQueryStatus.ArithmeticFault, value.Status);
                firstFault = value.RequestIndex; stopped = true;
            }
        }
        Assert.Equal(completed, evaluation.CompletedRootIndices); Assert.Equal(firstFault, evaluation.FirstFaultIndex);
    }

    // Keep all frozen field/hash assertions here, independently of the helper's numeric code mapping.
    private static void FrozenGraph(AdmittedEveNativeQuery query, DogmaGraph graph,
        IReadOnlyList<EveSemanticBinding> diagnostics)
    {
        Assert.Equal(graph.Definitions.Keys, query.InstancePlan.Definitions.Select(d => d.Record.Id));
        foreach (var actual in query.InstancePlan.Definitions)
        {
            var expected = graph.Definitions[actual.Record.Id];
            Assert.Equal(expected.Name, actual.Name); Assert.Equal(expected.UnitId, actual.UnitId);
            StaticDataFixture.Bits(expected.DefaultValue, actual.DefaultValue);
            Assert.Equal(expected.Stackable, actual.Stackable);
            Assert.Equal(expected.MinAttributeId, actual.MinAttributeId);
            Assert.Equal(expected.MaxAttributeId, actual.MaxAttributeId); Assert.NotEmpty(actual.Record.Sources);
        }
        Assert.Equal(graph.Items.Count, query.InstancePlan.Instances.Count);
        for (var i = 0; i < graph.Items.Count; i++)
        {
            var expected = graph.Items[i]; var actual = query.InstancePlan.Instances[i];
            Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.TypeId, actual.TypeId);
            Assert.Equal(expected.GroupId, actual.GroupId); Assert.Equal(expected.CategoryId, actual.CategoryId);
            Assert.Equal(expected.OwnerId, actual.OwnerId); Assert.Equal(expected.ShipId, actual.ShipId);
            Assert.Equal(expected.LocationId, actual.LocationId); Assert.Equal(expected.OtherId, actual.OtherId);
            Assert.Equal(expected.Online, actual.Online); Assert.Equal(expected.Overheated, actual.Overheated);
            Assert.Equal(expected.RequiredSkills.ToArray(), actual.RequiredSkills.ToArray());
            Assert.Equal(expected.Attributes.Keys, actual.Attributes.Keys);
            foreach (var (id, value) in expected.Attributes)
            {
                StaticDataFixture.Bits(value.Value, actual.Attributes[id].Value);
                Assert.Equal(value.Origin, actual.Attributes[id].Origin);
                Assert.NotEmpty(actual.Attributes[id].Source.Sources);
            }
        }
        var edges = query.Expansions.SelectMany(e => e.Edges).ToArray();
        Assert.Equal(graph.Modifiers.Count, edges.Length);
        for (var i = 0; i < edges.Length; i++)
        {
            var expected = graph.Modifiers[i]; var actual = edges[i];
            Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.SourceId, actual.SourceId);
            Assert.Equal(expected.SourceAttribute, actual.SourceAttribute);
            Assert.Equal(expected.TargetId, actual.TargetId);
            Assert.Equal(expected.TargetAttribute, actual.TargetAttribute);
            Assert.Equal(expected.Operation, actual.Operation); Assert.Equal(expected.EffectId, actual.EffectId);
            Assert.Equal(expected.PenaltyEligible, actual.PenaltyEligible);
            Assert.Equal(expected.PenaltyGroup, actual.PenaltyGroup);
            Assert.Null(expected.Formula); Assert.Null(actual.Formula);
        }
        NativeGraphOracle.CompareBindings(diagnostics, query.SemanticBindings);
        Assert.Equal(NativeGraphOracle.SelectionHash(query.Selections), query.SelectionSha256);
        Assert.Equal(NativeGraphOracle.GraphHash(query, graph), query.GraphSha256);
    }
}
