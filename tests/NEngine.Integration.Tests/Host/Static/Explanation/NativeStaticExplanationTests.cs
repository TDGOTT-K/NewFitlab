using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Explanation;

public sealed class ExplanationRealFixture : IDisposable
{
    internal InstanceFixture Instances { get; } = new();
    private readonly string directory = Path.Combine(StaticDataFixture.Root, "artifacts", "T120",
        Guid.NewGuid().ToString("N"));
    internal NEngine.Core.Data.SdeStore Store { get; }
    public ExplanationRealFixture() => Store = Instances.Store(directory);
    public void Dispose() => Directory.Delete(directory, true);
}

public sealed class NativeStaticExplanationTests(ExplanationRealFixture fixture)
    : IClassFixture<ExplanationRealFixture>
{
    [Theory]
    [InlineData("rifter-example-skills", false)] [InlineData("rifter-example-skills", true)]
    [InlineData("caracal-heavy-example-skills", false)] [InlineData("caracal-heavy-example-skills", true)]
    public void RealShipsAndSelectionRootInstanceReordersRetainFrozenSteps(string name, bool reordered)
    {
        var request = JsonNode.Parse(fixture.Instances.Request(name))!.AsObject();
        var rifter = name.StartsWith("rifter", StringComparison.Ordinal);
        if (reordered)
        {
            var items = request["items"]!.AsArray();
            var reversed = items.Select(i => i!.DeepClone()).Reverse().ToArray();
            items.Clear(); foreach (var item in reversed) items.Add(item);
        }
        EveNativeEffectSelection[] selections = rifter
            ? [new("module.gyro1", 89), new("module.gyro1", 92)] : [new("ship", 1024), new("ship", 5131)];
        StaticAttributeQuery[] roots = rifter
            ? [new("module.gun1", 64), new("module.gun2", 51), new("ship", 37), new("pilot", 192)]
            : [new("module.launcher1", 51), new("ship", 37), new("module.launcher2", 51), new("pilot", 192)];
        if (reordered) { Array.Reverse(selections); Array.Reverse(roots); }
        var service = new EveNativeStaticService(fixture.Instances.Data);
        var bytes = InstanceFixture.Bytes(request);
        var ordinary = ServiceAssertions.Check(service, bytes, selections, roots, fixture.Store);
        var result = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, selections, roots);
        Assert.Equal(EveNativeStaticState.Evaluated, result.State);
        var explanation = Assert.IsType<EveNativeQueryExplanation>(result.Explanation);
        Assert.Same(result.GraphAdmission!.Query, explanation.Query);
        Assert.Same(result.InstanceAdmission.Plan, explanation.Query.InstancePlan);
        ServiceAssertions.Plan(ordinary.InstanceAdmission.Plan!, result.InstanceAdmission.Plan!);
        ServiceAssertions.Bindings(ordinary.GraphAdmission!.SemanticBindings, result.GraphAdmission.SemanticBindings);
        ServiceAssertions.Evaluation(ordinary.Evaluation!, explanation.Evaluation);
        var frozen = NativeGraphOracle.Assemble(explanation.Query.InstancePlan, fixture.Store, selections);
        var checkedExplanation = ExplanationAssertions.Check(explanation.Query, frozen.Graph, frozen.Bindings);
        Assert.Equal(explanation.Events.Select(e => e.ReplayEvent),
            checkedExplanation.Events.Select(e => e.ReplayEvent));
        Assert.Contains(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.Apply);
    }

    [Fact]
    public void RejectionsPreserveInputPriorityAndPublishNoExplanation()
    {
        var service = new EveNativeStaticService(fixture.Instances.Data);
        foreach (var bytes in new[] { "{"u8.ToArray(), fixture.Instances.Request("rifter-example-skills") })
        {
            EveNativeEffectSelection[] selections = [new("module.missing", 99999)];
            StaticAttributeQuery[] roots = [new("ship", 37)];
            var expected = ServiceAssertions.Check(service, bytes, selections, roots);
            var result = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, selections, roots);
            Assert.Equal(expected.State, result.State);
            Assert.Equal(expected.InstanceAdmission.Error, result.InstanceAdmission.Error);
            Assert.Equal(expected.GraphAdmission?.Error, result.GraphAdmission?.Error);
            Assert.Null(result.Explanation);
            if (result.State == EveNativeStaticState.InstanceRejected) Assert.Null(result.GraphAdmission);
            else ServiceAssertions.Plan(expected.InstanceAdmission.Plan!, result.InstanceAdmission.Plan!);
        }
    }

    [Fact]
    public void CallsOwnCollectionsAndInterleavingNeverChangesOrdinaryEvaluation()
    {
        using var control = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request(false));
        var service = new EveNativeStaticService(control.Data);
        var bytes = InstanceFixture.Bytes(EffectFixture.Request(false));
        EveNativeEffectSelection[] selections = [new("module.gun2", 9000)];
        StaticAttributeQuery[] roots = [new("ship", 37)];
        var query = NativeGraphFixture.Query(control, selections, roots);
        var before = query.Evaluate(); var first = query.ExplainInitialEvaluation();
        var unrelated = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, [], [new("pilot", 192)]);
        var second = query.ExplainInitialEvaluation();
        Assert.NotSame(first, second); Assert.NotSame(first.Events, second.Events);
        Assert.NotSame(first.Slots, second.Slots); Assert.NotSame(first.Reads, second.Reads);
        Assert.Equal(first.Events.Select(e => e.ReplayEvent), second.Events.Select(e => e.ReplayEvent));
        ServiceAssertions.Evaluation(before, query.Evaluate());
        ServiceAssertions.Evaluation(before, first.Evaluation); ServiceAssertions.Evaluation(before, second.Evaluation);
        Assert.Single(unrelated.Explanation!.Reads); Assert.Empty(unrelated.Explanation.Query.Selections);
        foreach (var type in new[] { typeof(EveNativeQueryExplanation), typeof(EveNativeExplanationEvent),
            typeof(EveNativeExplanationSlot), typeof(EveNativeExplanationRead),
            typeof(EveNativeStaticExplanationResult) })
        {
            Assert.True(type.IsSealed); Assert.Empty(type.GetConstructors());
            Assert.All(type.GetProperties(), property => Assert.Null(property.SetMethod));
        }
    }
}
