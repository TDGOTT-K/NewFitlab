using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeValidation;

internal static class ChargeAssertions
{
    internal static JsonNode Json(object value) => JsonSerializer.SerializeToNode(value, CalibrationCapture.Options)!;
    internal static JsonObject Read(string directory, string file) => JsonNode.Parse(File.ReadAllBytes(
        Path.Combine(StaticDataFixture.Root, "tests/NEngine.Integration.Tests/NativeFitting", directory, file)))!
        .AsObject();
    internal static object Identity(EveStaticRecord record) => new
    { record.Table, record.Id, record.Status, Sources = record.Sources.Select(s => new { s.File, s.Line }).ToArray() };

    internal static void Equal(JsonNode? expected, JsonNode? actual)
    {
        if (expected is JsonObject e && actual is JsonObject a)
        {
            Assert.Equal(e.Select(p => p.Key).Order(StringComparer.Ordinal),
                a.Select(p => p.Key).Order(StringComparer.Ordinal));
            foreach (var pair in e) Equal(pair.Value, a[pair.Key]);
        }
        else if (expected is JsonArray es && actual is JsonArray items)
        {
            Assert.Equal(es.Count, items.Count);
            for (var i = 0; i < es.Count; i++) Equal(es[i], items[i]);
        }
        else Assert.True(JsonNode.DeepEquals(expected, actual),
            "Expected " + expected?.ToJsonString() + "; actual " + actual?.ToJsonString());
    }

    internal static void Failure(JsonNode? frozen, EveOrdinaryChargeResult result)
    {
        if (frozen is null)
        {
            Assert.Null(result.Failure); Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, result.Status);
            return;
        }
        var f = Assert.IsType<EveOrdinaryChargeFailure>(result.Failure);
        Equal(frozen, Json(new { f.Code, f.Message, f.Details, f.Issues }));
        Assert.Equal(EveOrdinaryChargeStatus.Rejected, result.Status);
    }

    internal static void Sources(JsonNode frozen, EveOrdinaryChargeResult result)
    {
        foreach (var attempt in result.Attempts)
        {
            var pair = frozen.AsArray()[attempt.Pair.PairIndex]!;
            var side = pair[ReferenceEquals(attempt.Instance, attempt.Pair.Module) ? "Module" : "Charge"]!;
            Equal(side["TypeSource"], Json(Identity(attempt.Instance.TypeSource!)));
            var expected = side["ExplicitPairInputs"]!.AsArray().SingleOrDefault(a =>
                a!["Raw"]!["AttributeId"]!.GetValue<int>() == attempt.AttributeId);
            if (expected is null)
            {
                Assert.Null(attempt.Raw.Value); Assert.Null(attempt.Raw.Source);
                Assert.Equal(EveAttributeValueStatus.ValueMissing, attempt.Raw.Status);
            }
            else
            {
                Equal(expected["Raw"]!["Value"], Json(attempt.Raw.Value!));
                Equal(expected["Raw"]!["UnitId"], Json(attempt.Raw.UnitId!));
                Equal(expected["Instance"]!["Source"], Json(Identity(attempt.Raw.Source!)));
                Assert.Equal(EveAttributeValueOrigin.Explicit, attempt.Raw.Origin);
            }
            Assert.Same(result.Plan.Instances[attempt.InstanceIndex], attempt.Instance);
            Assert.Same(result.Plan.Data.Attributes.Single(d => d.Record.Id == attempt.AttributeId),
                attempt.Definition);
            if (attempt.Raw.Source is { } source)
            {
                Assert.True(result.Plan.Data.TryGetRecord(source.Table, source.Id, out var original));
                Assert.Same(original, source);
            }
        }
        foreach (var complete in result.CompletedPairs)
        {
            var pair = complete.Pair;
            Assert.Same(result.Plan.Instances[pair.ModuleInstanceIndex], pair.Module);
            Assert.Same(result.Plan.Instances[pair.ChargeInstanceIndex], pair.Charge);
            Assert.Same(result.Plan.Data.TypeDogma.Single(d => d.Record.Id == pair.Module.TypeId), pair.ModuleDogma);
            Assert.Same(result.Plan.Data.TypeDogma.Single(d => d.Record.Id == pair.Charge.TypeId), pair.ChargeDogma);
            Equal(frozen[pair.PairIndex]!["Module"]!["TypeSource"], Json(Identity(pair.ModuleTypeSource)));
            Equal(frozen[pair.PairIndex]!["Charge"]!["TypeSource"], Json(Identity(pair.ChargeTypeSource)));
        }
        foreach (var input in result.ValidatedInputs) Assert.Contains(result.Attempts, a => ReferenceEquals(a, input));
    }

    internal static void Pending(EveFitInstancePlan plan)
    {
        Assert.Equal(EveFitPendingStatus.Pending, plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Resources);
    }
}
