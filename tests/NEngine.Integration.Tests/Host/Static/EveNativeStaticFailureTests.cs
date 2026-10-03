using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static;

public sealed class EveNativeStaticFailureTests
{
    [Theory]
    [InlineData("json", EveFitInstanceFailure.Json)]
    [InlineData("duplicate", EveFitInstanceFailure.Identity)]
    [InlineData("identity", EveFitInstanceFailure.Identity)]
    [InlineData("state", EveFitInstanceFailure.State)]
    [InlineData("capability", EveFitInstanceFailure.Capability)]
    public void Instance_errors_take_priority_over_invalid_selections_and_queries(
        string problem, EveFitInstanceFailure failure)
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(), InstanceFixture.BasicRequest());
        var request = InstanceFixture.BasicRequest();
        switch (problem)
        {
            case "duplicate": request["items"]!.AsArray().Add(request["items"]![0]!.DeepClone()); break;
            case "identity": request["buildNumber"] = 1; break;
            case "state": request["items"]![0]!["online"] = false;
                request["items"]![0]!["active"] = true; break;
            case "capability": request["inventory"] = new JsonObject(); break;
        }
        var bytes = problem == "json" ? Encoding.UTF8.GetBytes("{") : InstanceFixture.Bytes(request);
        var result = ServiceAssertions.Check(new(fixture.Data), bytes, null!, null!);
        Assert.Equal(failure, result.InstanceAdmission.Error!.Category);
        Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation);
    }

    [Theory]
    [InlineData("null-selection", EveNativeGraphFailure.Selections, "selections")]
    [InlineData("duplicate-selection", EveNativeGraphFailure.Selections, "selections[1]")]
    [InlineData("bad-source", EveNativeGraphFailure.Effect, "selections[0]")]
    [InlineData("bad-effect", EveNativeGraphFailure.Effect, "selections[0]")]
    [InlineData("adapter", EveNativeGraphFailure.RequiresAdapter, "selections[0]")]
    [InlineData("null-query", EveNativeGraphFailure.Queries, "queries")]
    [InlineData("empty-query", EveNativeGraphFailure.Budget, "queries")]
    [InlineData("duplicate-query", EveNativeGraphFailure.Queries, "queries[1]")]
    public void Graph_failures_are_preserved_without_evaluation(string problem,
        EveNativeGraphFailure failure, string path)
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(), InstanceFixture.BasicRequest());
        EveNativeEffectSelection[]? selections = []; StaticAttributeQuery[]? roots = [new("ship", 37)];
        switch (problem)
        {
            case "null-selection": selections = null; break;
            case "duplicate-selection": selections = [new("module.a", 9000), new("module.a", 9000)]; break;
            case "bad-source": selections = [new("missing", 9000)]; break;
            case "bad-effect": selections = [new("ship", 9999)]; break;
            case "adapter": selections = [new("module.a", 101)]; break;
            case "null-query": roots = null; break;
            case "empty-query": roots = []; break;
            case "duplicate-query": roots = [new("ship", 37), new("ship", 37, true)]; break;
        }
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(InstanceFixture.BasicRequest()),
            selections!, roots!);
        Assert.Equal(EveNativeStaticState.GraphRejected, result.State);
        Assert.Equal(failure, result.GraphAdmission!.Error!.Category);
        Assert.Equal(path, result.GraphAdmission.Error.Path);
        if (problem == "bad-source")
            Assert.Equal(EveDeclarativeFailure.Source, result.GraphAdmission.Error.EffectError!.Category);
        if (problem == "bad-effect")
            Assert.Equal(EveDeclarativeFailure.Effect, result.GraphAdmission.Error.EffectError!.Category);
    }

    [Fact]
    public void Full_graph_rejection_is_distinct_from_numeric_fault_or_unknown_root()
    {
        var files = NativeGraphFixture.Files(modifiers: [EffectFixture.Modifier(function: "LocationModifier",
            operation: 2, from: 114)]);
        var request = InstanceFixture.BasicRequest();
        request["items"] = new JsonArray(new[] { "a", "a.9000.0.module.b", "b.9000.0.module.c", "c" }
            .Select(id => (JsonNode?)new JsonObject { ["id"] = id, ["typeId"] = 20 }).ToArray());
        using var fixture = new EffectFixture(files, request);
        EveNativeEffectSelection[] selections = [new("module.a", 9000), new("module.a.9000.0.module.b", 9000)];
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(request),
            selections, [new("unknown", 99999)]);
        Assert.Equal(EveNativeGraphFailure.Graph, result.GraphAdmission!.Error!.Category);
        Assert.NotEqual(NEngine.Dogma.GraphError.None, result.GraphAdmission.Error.GraphError);
        Assert.Null(result.Evaluation);
        var frozen = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, selections);
        Assert.Equal("DOGMA_GRAPH", Assert.Throws<EngineException>(() => new DogmaEvaluator(frozen.Graph)).Code);
    }

    [Fact]
    public void Prescreened_roots_and_signed_zero_remain_available_or_unavailable_in_original_positions()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, definitions =>
        {
            definitions.Single(d => d["_key"]!.GetValue<int>() == 653)["defaultValue"] = 0.0;
            definitions.Single(d => d["_key"]!.GetValue<int>() == 654)["defaultValue"] = -0.0;
        });
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        StaticAttributeQuery[] roots = [new("ship", 114), new("missing", 37), new("ship", 99999),
            new("ship", 653), new("ship", 596), new("module.a", 653, true), new("ship", 654, true)];
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(InstanceFixture.BasicRequest()),
            [], roots, fixture.Store);
        Assert.Equal(new[] { StaticQueryStatus.Success, StaticQueryStatus.UnknownItem,
            StaticQueryStatus.UnknownAttribute, StaticQueryStatus.DefaultNotAllowed, StaticQueryStatus.MissingValue,
            StaticQueryStatus.Success, StaticQueryStatus.Success }, result.Evaluation!.Results.Select(v => v.Status));
        Assert.Equal(new[] { 0, 5, 6 }, result.Evaluation.CompletedRootIndices);
        Assert.Equal(long.MinValue, result.Evaluation.Results[0].ValueBits);
        Assert.Equal(0L, result.Evaluation.Results[5].ValueBits);
        Assert.Equal(long.MinValue, result.Evaluation.Results[6].ValueBits);
        Assert.All(result.Evaluation.Results.Skip(1).Take(4), value => Assert.Null(value.ValueBits));
        Assert.Equal(-1, result.Evaluation.FirstFaultIndex); Assert.Equal(-1, result.Evaluation.UnsupportedQueryIndex);
    }

    [Theory]
    [InlineData(5, 0.0, true, AttributeFault.DivideByZero)]
    [InlineData(2, 2.0, false, AttributeFault.DefaultMissing)]
    [InlineData(2, 1.7976931348623157E308, true, AttributeFault.NonFinite)]
    public void Numeric_failure_retains_success_prefix_and_unavailable_roots_and_stops_suffix(
        int operation, double source, bool hasSource, AttributeFault fault)
    {
        var files = NativeGraphFixture.Files(operation, source, hasSource);
        if (fault == AttributeFault.NonFinite) NativeGraphFixture.SetAttributes(files, 10, (37, double.MaxValue));
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(InstanceFixture.BasicRequest()),
            [new("module.a", 9000)], [new("ship", 114), new("missing", 37), new("ship", 37),
                new("ship", 596), new("module.a", 182)], fixture.Store);
        var evaluation = result.Evaluation!;
        Assert.Equal(EveNativeStaticState.Evaluated, result.State);
        Assert.Equal(2, evaluation.FirstFaultIndex); Assert.Equal(new[] { 0 }, evaluation.CompletedRootIndices);
        Assert.Equal(fault, evaluation.Results[2].Fault);
        Assert.Equal(fault == AttributeFault.DefaultMissing ? StaticQueryStatus.MissingValue
            : StaticQueryStatus.ArithmeticFault, evaluation.Results[2].Status);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[1].Status);
        Assert.Equal(StaticQueryStatus.MissingValue, evaluation.Results[3].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, evaluation.Results[4].Status);
        Assert.All(evaluation.Results.Skip(1), value => Assert.Null(value.ValueBits));
        // An intervening request without effects must not reset or alter the prior failed result.
        var service = new EveNativeStaticService(fixture.Data);
        ServiceAssertions.Check(service, InstanceFixture.Bytes(InstanceFixture.BasicRequest()), [], [new("ship", 37)],
            fixture.Store);
        var repeated = service.Evaluate(InstanceFixture.Bytes(InstanceFixture.BasicRequest()),
            [new("module.a", 9000)], [new("ship", 114), new("missing", 37), new("ship", 37),
                new("ship", 596), new("module.a", 182)]);
        ServiceAssertions.Evaluation(evaluation, repeated.Evaluation!);
    }

    [Fact]
    public void Assignment_conflict_compares_both_zero_signs_without_coercion()
    {
        var files = NativeGraphFixture.Files(source: -0.0, modifiers:
            [EffectFixture.Modifier(function: "ItemModifier", operation: 7, from: 114),
                EffectFixture.Modifier(function: "ItemModifier", operation: 7, from: 116)]);
        NativeGraphFixture.SetAttributes(files, 20, (116, 0.0));
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(InstanceFixture.BasicRequest()),
            [new("module.a", 9000)], [new("module.a", 114), new("module.a", 116), new("ship", 37)], fixture.Store);
        Assert.Equal(long.MinValue, result.Evaluation!.Results[0].ValueBits);
        Assert.Equal(0L, result.Evaluation.Results[1].ValueBits);
        Assert.Equal(AttributeFault.AssignmentConflict, result.Evaluation.Results[2].Fault);
        Assert.Equal(new[] { 0, 1 }, result.Evaluation.CompletedRootIndices);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unsupported_cycle_retains_position_even_when_earlier_fault_masks_it(bool earlierFault)
    {
        var files = NativeGraphFixture.Files(operation: 5, source: 0);
        NativeGraphFixture.SetAttributes(files, 10, (116, 1));
        var effectRows = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("dogmaEffects")])
            .Select(row => JsonNode.Parse(row)!.AsObject()).ToList();
        effectRows.Add(EffectFixture.Effect(9001, [EffectFixture.Modifier(domain: "itemID",
            function: "ItemModifier", operation: 2, from: 116, target: 116)]));
        InstanceFixture.Rows(files, "dogmaEffects", effectRows.ToArray());
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        EveNativeEffectSelection[] selections = earlierFault ? [new("module.a", 9000), new("ship", 9001)]
            : [new("ship", 9001)];
        StaticAttributeQuery[] roots = earlierFault ? [new("ship", 114), new("ship", 37), new("ship", 116),
            new("module.a", 114), new("unknown", 37)]
            : [new("ship", 114), new("ship", 116), new("module.a", 114), new("unknown", 37)];
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(InstanceFixture.BasicRequest()),
            selections, roots, fixture.Store);
        var evaluation = result.Evaluation!;
        Assert.Equal(earlierFault ? 2 : 1, evaluation.UnsupportedQueryIndex);
        Assert.Equal(earlierFault ? 1 : -1, evaluation.FirstFaultIndex);
        var unsupported = evaluation.Results[evaluation.UnsupportedQueryIndex];
        Assert.Equal(earlierFault ? StaticQueryStatus.NotEvaluated : StaticQueryStatus.UnsupportedCycle,
            unsupported.Status);
        Assert.Equal(AttributeFault.None, unsupported.Fault); Assert.Null(unsupported.ValueBits);
        Assert.Equal(StaticQueryStatus.NotEvaluated, evaluation.Results[earlierFault ? 3 : 2].Status);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[^1].Status);
        Assert.Equal(new[] { 0 }, evaluation.CompletedRootIndices);
    }

    [Fact]
    public void Resolved_no_targets_is_an_accepted_explicit_selection()
    {
        var files = NativeGraphFixture.Files(modifiers: [EffectFixture.Modifier(domain: "otherID",
            function: "ItemModifier", operation: 2, from: 114)]);
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(InstanceFixture.BasicRequest()),
            [new("ship", 9000)], [new("ship", 37)], fixture.Store);
        Assert.Equal(EveDeclarativeEffectState.ResolvedNoTargets, result.GraphAdmission!.Query!.Expansions[0].State);
        Assert.Empty(result.GraphAdmission.Query.Expansions[0].Edges);
        Assert.Equal(10.0, result.Evaluation!.Results[0].Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mounted_diagnostics_and_later_signature_failure_preserve_full_order_and_source(bool laterFailure)
    {
        var mounted = EffectFixture.Modifier(function: "LocationRequiredSkillModifier", skill: 3319);
        var files = EffectFixture.Control(6110, [mounted]);
        NativeGraphFixture.SetAttributes(files, 10, (547, 5));
        if (laterFailure)
        {
            var rows = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("dogmaEffects")])
                .Select(row => JsonNode.Parse(row)!.AsObject()).ToList();
            rows.Add(EffectFixture.Effect(9000, [EffectFixture.Modifier(
                function: "LocationRequiredSkillModifier", skill: 3319)]));
            InstanceFixture.Rows(files, "dogmaEffects", rows.ToArray());
        }
        var request = EffectFixture.Request();
        using var fixture = new EffectFixture(files, request);
        var service = new EveNativeStaticService(fixture.Data);
        EveNativeEffectSelection[] selections = laterFailure ? [new("ship", 6110), new("ship", 9000)]
            : [new("ship", 6110)];
        var result = ServiceAssertions.Check(service, InstanceFixture.Bytes(request), selections,
            [new("charge.gun2", 37)], laterFailure ? null : fixture.Store);
        var bindings = result.GraphAdmission!.SemanticBindings;
        Assert.Equal(laterFailure ? 2 : 1, bindings.Count);
        Assert.Equal(new[] { "charge.gun10", "charge.gun2" }, bindings[0].TargetIds);
        Assert.Equal(EveSemanticBindingState.BoundPayload, bindings[0].BindingState);
        Assert.Equal(EveSemanticConsumerState.ConventionalMissileAttributeConsumer, bindings[0].ConsumerState);
        Assert.Equal(EveSemanticExecutionState.RequiresRuntimeAdmissionAndActionValidation,
            bindings[0].ExecutionState);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)bindings[0].TargetIds).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveDeclarativeSemanticBinding>)bindings).Clear());
        var frozen = NativeGraphOracle.Assemble(result.InstanceAdmission.Plan!, fixture.Store, selections,
            laterFailure ? "DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED" : null);
        NativeGraphOracle.CompareBindings(frozen.Bindings, bindings);
        if (laterFailure)
        {
            var error = result.GraphAdmission.Error!;
            Assert.Equal(EveNativeStaticState.GraphRejected, result.State);
            Assert.Equal(1, error.SelectionIndex); Assert.Equal("selections[1]", error.Path);
            Assert.Equal(EveDeclarativeFailure.Payload, error.EffectError!.Category);
            Assert.Equal("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", error.EffectError.Code);
            Assert.Equal(0, error.EffectError.ModifierIndex);
            Assert.NotEmpty(error.EffectError.Source!.Sources);
            Assert.Equal(9000, error.EffectError.Source.Id);
            Assert.Equal(EveSemanticBindingState.UnverifiedSignature, bindings[1].BindingState);
            Assert.Empty(bindings[1].TargetIds); Assert.Null(result.GraphAdmission.Query);
            Assert.Null(result.Evaluation);
        }
        else
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(1.25 * 1.05), result.Evaluation!.Results[0].ValueBits);
            Assert.Equal("charge.gun2", result.Evaluation.Results[0].Item!.Id);
            var edge = Assert.Single(result.Evaluation.Results[0].Modifiers);
            Assert.Equal(0, edge.SelectionIndex); Assert.Equal(6110, edge.EffectSource.Id);
            Assert.NotEmpty(edge.EffectSource.Sources);
        }
    }
}
