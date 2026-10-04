using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.PilotMissileDamage;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary;

public sealed class OrdinaryFaultTests
{
    [Theory]
    [InlineData(5, 0.0, true, AttributeFault.DivideByZero, "DOGMA_DIVIDE_BY_ZERO")]
    [InlineData(2, 2.0, false, AttributeFault.DefaultMissing, "DOGMA_DEFAULT_MISSING")]
    [InlineData(2, double.MaxValue, true, AttributeFault.NonFinite, "NON_FINITE")]
    public void NumericFaultsKeepExactPositionSuccessfulPrefixAndUncomputedSuffix(int operation, double source,
        bool hasSource, AttributeFault fault, string code)
    {
        var files = ApplicationFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "ItemModifier", operation: operation, from: 114)]);
        NativeGraphFixture.SetAttributes(files, 10, (37, fault == AttributeFault.NonFinite ? double.MaxValue : 10),
            (114, -0.0));
        if (hasSource) NativeGraphFixture.SetAttributes(files, 20, (114, source));
        Numeric.NumericFixture.Complete(files);
        var request = ApplicationFixture.Request();
        request["skills"] = new System.Text.Json.Nodes.JsonObject
        { ["3319"] = 1, ["3320"] = 1, ["3321"] = 1 };
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        using var fixture = new EffectFixture(files, request);
        var service = new EveNativeStaticService(fixture.Data);
        StaticAttributeQuery[] roots = [new("ship", 114), new("missing", 37), new("ship", 37),
            new("ship", 596), new("module.a", 182)];
        var bytes = InstanceFixture.Bytes(request);
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, roots);
        var actual = service.EvaluateOrdinary(bytes, roots);
        Assert.Equal(EveNativeStaticState.Evaluated, actual.State); Assert.Equal(actual.State, explained.State);
        OrdinaryAssertions.Identity(actual.InstanceAdmission, actual.Application!, actual.GraphAdmission!.Query!);
        var evaluation = actual.Evaluation!;
        ServiceAssertions.Evaluation(evaluation, explained.Explanation!.Evaluation);
        Assert.Equal(2, evaluation.FirstFaultIndex); Assert.Equal(-1, evaluation.UnsupportedQueryIndex);
        Assert.Equal(new[] { 0 }, evaluation.CompletedRootIndices);
        Assert.Equal(long.MinValue, evaluation.Results[0].ValueBits);
        Assert.Equal(fault, evaluation.Results[2].Fault);
        Assert.Equal(fault == AttributeFault.DefaultMissing ? StaticQueryStatus.MissingValue
            : StaticQueryStatus.ArithmeticFault, evaluation.Results[2].Status);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[1].Status);
        Assert.Equal(StaticQueryStatus.MissingValue, evaluation.Results[3].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, evaluation.Results[4].Status);
        Assert.All(evaluation.Results.Skip(1), value => Assert.Null(value.ValueBits));
        Assert.Equal(new[] { 0, 2 }, explained.Explanation.Reads.Select(r => r.RequestIndex));
        OrdinaryAssertions.Explanation(explained.Explanation);
        var frozen = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, [new("module.a", 9000)]);
        var evaluator = new DogmaEvaluator(frozen.Graph);
        StaticDataFixture.Bits(evaluator.Evaluate("ship", 114).Value, evaluation.Results[0].Value);
        Assert.Equal(code, Assert.Throws<EngineException>(() => evaluator.Evaluate("ship", 37)).Code);
        var interleaved = service.EvaluateOrdinary(bytes, [new("module.a", 182)]);
        Assert.Equal(StaticQueryStatus.Success, interleaved.Evaluation!.Results[0].Status);
        ServiceAssertions.Evaluation(evaluation, service.EvaluateOrdinary(bytes, roots).Evaluation!);
    }

    [Theory]
    [InlineData(0)] [InlineData(-1)]
    public void PilotFormulaFaultUsesTheSameExplanationAndOriginalTrigger(double scalar)
    {
        var request = PilotDamageFixture.Request();
        request["skills"] = new System.Text.Json.Nodes.JsonObject
        { ["3319"] = 1, ["3320"] = 1, ["3321"] = 1 };
        request["items"]![0]!["slotIndex"] = 0;
        request["items"]![1]!["slotIndex"] = 1;
        var files = Numeric.NumericFixture.Complete(PilotDamageFixture.Files(scalar));
        var dogma = ApplicationFixture.Rows(files, "typeDogma");
        dogma.Single(r => r["_key"]!.GetValue<int>() == 20)["dogmaAttributes"]!.AsArray().Add(
            new System.Text.Json.Nodes.JsonObject { ["attributeID"] = 604, ["value"] = 30 });
        InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        var attributes = ApplicationFixture.Rows(files, "dogmaAttributes");
        attributes.Add(InstanceFixture.Attribute(604, 115));
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        units.Add(new System.Text.Json.Nodes.JsonObject { ["_key"] = 115, ["name"] = "Group ID" });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        NativeFitting.WeaponSourceValidation.WeaponSourceFixture.Complete(files, 20, 30, false);
        using var fixture = new EffectFixture(files, request);
        var service = new EveNativeStaticService(fixture.Data);
        var bytes = InstanceFixture.Bytes(request);
        StaticAttributeQuery[] roots = [new("pilot", 212, true), new("charge.gun2", 114), new("ship", 49)];
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, roots);
        var actual = service.EvaluateOrdinary(bytes, roots);
        Assert.Equal(EveNativeStaticState.Evaluated, actual.State);
        Assert.Equal(actual.State, explained.State);
        Assert.Equal(1, actual.Evaluation!.FirstFaultIndex);
        Assert.Equal(new[] { 0 }, actual.Evaluation.CompletedRootIndices);
        Assert.Equal(AttributeFault.FormulaDomain, actual.Evaluation.Results[1].Fault);
        Assert.Equal(StaticQueryStatus.NotEvaluated, actual.Evaluation.Results[2].Status);
        ServiceAssertions.Evaluation(actual.Evaluation, explained.Explanation!.Evaluation);
        OrdinaryAssertions.Explanation(explained.Explanation);
        Assert.Contains(explained.Explanation.Events, e => e.Modifier?.Edge.Formula is not null
            && e.Modifier.EffectSource.Id == 101 && e.RelatedKey == new AttributeKey("pilot", 212));
    }
}
