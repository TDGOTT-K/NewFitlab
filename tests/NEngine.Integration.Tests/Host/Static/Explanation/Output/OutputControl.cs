using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Explanation.Output;

internal static class OutputControl
{
    internal static EveNativeStaticExplanationResult Check(EffectFixture fixture, JsonObject request,
        EveNativeEffectSelection[] selections, StaticAttributeQuery[] roots, bool nonFinite = false)
    {
        var service = new EveNativeStaticService(fixture.Data);
        var bytes = InstanceFixture.Bytes(request);
        var ordinary = ServiceAssertions.Check(service, bytes, selections, roots, fixture.Store);
        var result = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, selections, roots);
        var explanation = Assert.IsType<EveNativeQueryExplanation>(result.Explanation);
        ServiceAssertions.Evaluation(ordinary.Evaluation!, explanation.Evaluation);
        if (!nonFinite)
        {
            var frozen = NativeGraphOracle.Assemble(explanation.Query.InstancePlan, fixture.Store, selections);
            var checkedExplanation = ExplanationAssertions.Check(explanation.Query, frozen.Graph, frozen.Bindings);
            Assert.Equal(checkedExplanation.Events.Select(e => e.ReplayEvent),
                explanation.Events.Select(e => e.ReplayEvent));
            Assert.Equal(checkedExplanation.Slots.Select(s => s.ReplaySlot),
                explanation.Slots.Select(s => s.ReplaySlot));
        }
        ExplanationOutputAssertions.Check(result);
        return result;
    }
}
