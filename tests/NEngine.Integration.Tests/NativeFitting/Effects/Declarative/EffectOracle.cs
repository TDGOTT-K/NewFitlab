using System.Reflection;
using System.Runtime.ExceptionServices;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Effects.Declarative;

internal static class EffectOracle
{
    internal static EveDeclarativeEffectResult Compare(EffectFixture fixture, string sourceId, int effectId)
    {
        var plan = fixture.Plan;
        var graph = Graph(plan);
        var source = graph.Items.Single(i => i.Id == sourceId);
        var effect = fixture.Data.Effects.Single(e => e.Record.Id == effectId);
        var edges = new List<DogmaModifier>();
        var bindings = new List<EveSemanticBinding>();
        EngineException? failure = null;
        int? failedOrdinal = null;
        var ordinal = 0;
        try
        {
            for (; ordinal < effect.Modifiers.Count; ordinal++)
            {
                var modifier = effect.Modifiers[ordinal].Raw;
                var operation = (int)Invoke("Operation", modifier);
                var targets = EveSemanticTargets.Resolve(fixture.Store, graph, source,
                    effectId, ordinal, modifier, bindings);
                foreach (var target in targets)
                    edges.Add((DogmaModifier)Invoke("Bind", source, effectId, ordinal, modifier, target,
                        operation, source.CategoryId == 7 && source.Id != "mode" && effect.CategoryId != 5));
            }
        }
        catch (EngineException ex) { failure = ex; failedOrdinal = ordinal; }
        var actual = EveDeclarativeEffectExpansion.Compile(plan, fixture.Data, sourceId, effectId);
        if (failure is not null)
        {
            Assert.Null(actual.Expansion); Assert.False(actual.Succeeded);
            Assert.NotNull(actual.Error); Assert.Equal(failure.Code, actual.Error.Code);
            Assert.Contains(actual.Error.Detail, failure.Message, StringComparison.Ordinal);
            Assert.Equal(failedOrdinal, actual.Error.ModifierIndex);
            Assert.Same(effect.Record, actual.Error.Source);
            Assert.Contains($"/modifierInfo/{failedOrdinal}/", actual.Error.Path, StringComparison.Ordinal);
        }
        else
        {
            Assert.Null(actual.Error); Assert.True(actual.Succeeded);
            var expansion = Assert.IsType<EveDeclarativeEffectPlan>(actual.Expansion);
            Assert.Equal(plan.InputSha256, expansion.InputSha256);
            Assert.Equal(plan.Binding, expansion.Binding);
            Assert.Equal(plan.SubsetSha256, expansion.SubsetSha256);
            Assert.Equal(plan.SourceManifestSha256, expansion.SourceManifestSha256);
            Assert.Equal(sourceId, expansion.SourceId); Assert.Equal(effectId, expansion.EffectId);
            Assert.Same(effect.Record, expansion.EffectSource);
            Assert.Equal(effect.Modifiers.Count == 0 ? EveDeclarativeEffectState.RequiresAdapter
                : edges.Count == 0 ? EveDeclarativeEffectState.ResolvedNoTargets
                : EveDeclarativeEffectState.ResolvedTargets, expansion.State);
            Assert.Equal(edges.Count, expansion.Edges.Count);
            for (var i = 0; i < edges.Count; i++) Edge(edges[i], expansion.Edges[i]);
        }
        Assert.Equal(bindings.Count, actual.SemanticBindings.Count);
        for (var i = 0; i < bindings.Count; i++) Binding(bindings[i], actual.SemanticBindings[i]);
        return actual;
    }

    private static object Invoke(string name, params object[] args)
    {
        var type = typeof(DogmaGraph).Assembly.GetType("NEngine.Core.Dogma.DogmaDeclarativeModifiers", true)!;
        var method = type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;
        try { return method.Invoke(null, args)!; }
        catch (TargetInvocationException ex) when (ex.InnerException is { } inner)
        { ExceptionDispatchInfo.Capture(inner).Throw(); throw; }
    }

    internal static DogmaGraph Graph(EveFitInstancePlan plan)
    {
        var graph = new DogmaGraph();
        foreach (var instance in plan.Instances)
        {
            var item = new DogmaItem
            {
                Id = instance.Id, TypeId = instance.TypeId, GroupId = instance.GroupId,
                CategoryId = instance.CategoryId, OwnerId = instance.OwnerId, ShipId = instance.ShipId,
                LocationId = instance.LocationId, OtherId = instance.OtherId, Online = instance.Online,
                Overheated = instance.Overheated,
                RequiredSkills = instance.RequiredSkills.ToDictionary(p => p.Key, p => p.Value),
                Attributes = instance.Attributes.ToDictionary(p => p.Key,
                    p => new DogmaValue(p.Value.Value, p.Value.Origin)),
            };
            foreach (var (id, value) in instance.Attributes)
            {
                StaticDataFixture.Bits(value.Value, item.Attributes[id].Value);
                Assert.Equal(value.Origin, item.Attributes[id].Origin);
            }
            graph.Items.Add(item);
        }
        return graph;
    }

    private static void Edge(DogmaModifier expected, EveDeclarativeEdge actual)
    {
        Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.SourceId, actual.SourceId);
        Assert.Equal(expected.SourceAttribute, actual.SourceAttribute);
        Assert.Equal(expected.TargetId, actual.TargetId);
        Assert.Equal(expected.TargetAttribute, actual.TargetAttribute);
        Assert.Equal(expected.Operation, actual.Operation);
        Assert.Equal(expected.PenaltyEligible, actual.PenaltyEligible);
        Assert.Equal(expected.EffectId, actual.EffectId);
        Assert.Equal(expected.PenaltyGroup, actual.PenaltyGroup);
        Assert.Null(expected.Formula); Assert.Null(actual.Formula);
    }

    private static void Binding(EveSemanticBinding expected, EveDeclarativeSemanticBinding actual)
    {
        Assert.Equal(expected.SourceId, actual.SourceId); Assert.Equal(expected.EffectId, actual.EffectId);
        Assert.Equal(expected.ModifierIndex, actual.ModifierIndex);
        Assert.Equal(expected.TargetAttribute, actual.TargetAttribute);
        Assert.Equal(expected.BindingState switch
        {
            "unverified_signature" => EveSemanticBindingState.UnverifiedSignature,
            "bound_payload" => EveSemanticBindingState.BoundPayload,
            "resolved_no_mounted_payload" => EveSemanticBindingState.ResolvedNoMountedPayload,
            _ => throw new InvalidOperationException("Unexpected frozen binding state: " + expected.BindingState),
        }, actual.BindingState);
        Assert.Equal(expected.TargetIds, actual.TargetIds);
        Assert.Equal(expected.ConsumerState switch
        {
            "unknown" => EveSemanticConsumerState.Unknown,
            "unsupported_launcher_consumer" => EveSemanticConsumerState.UnsupportedLauncherConsumer,
            "conventional_missile_attribute_consumer" => EveSemanticConsumerState.ConventionalMissileAttributeConsumer,
            _ => throw new InvalidOperationException("Unexpected frozen consumer state: " + expected.ConsumerState),
        }, actual.ConsumerState);
        Assert.Equal(expected.ExecutionState switch
        {
            "not_evaluated" => EveSemanticExecutionState.NotEvaluated,
            "requires_runtime_admission_and_action_validation" =>
                EveSemanticExecutionState.RequiresRuntimeAdmissionAndActionValidation,
            _ => throw new InvalidOperationException("Unexpected frozen execution state: " + expected.ExecutionState),
        }, actual.ExecutionState);
        Assert.Equal(expected.RuleVersion, actual.RuleVersion);
    }
}
