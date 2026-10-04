using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.WeaponSources;

internal static class WeaponSourceHostAssertions
{
    internal static void Sources(JsonNode frozen, EveOrdinaryChargeResult result, params int[][] order)
    {
        WeaponValidationAssertions.Owned(result, order);
        foreach (var attempt in result.Attempts)
        {
            // Every new input is checked by Owned; the original group/size frozen comparison stays complete.
            if (attempt.AttributeId is not (604 or 605 or 606 or 609 or 610 or 128)) continue;
            var pair = frozen.AsArray()[attempt.Pair.PairIndex]!;
            var side = pair[ReferenceEquals(attempt.Instance, attempt.Pair.Module) ? "Module" : "Charge"]!;
            ChargeAssertions.Equal(side["TypeSource"], ChargeAssertions.Json(
                ChargeAssertions.Identity(attempt.Instance.TypeSource!)));
            var expected = side["ExplicitPairInputs"]!.AsArray().SingleOrDefault(a =>
                a!["Raw"]!["AttributeId"]!.GetValue<int>() == attempt.AttributeId);
            if (expected is null)
            {
                Assert.Null(attempt.Raw.Value); Assert.Null(attempt.Raw.Source);
                Assert.Equal(EveAttributeValueStatus.ValueMissing, attempt.Raw.Status);
            }
            else
            {
                ChargeAssertions.Equal(expected["Raw"]!["Value"], ChargeAssertions.Json(attempt.Raw.Value!));
                ChargeAssertions.Equal(expected["Raw"]!["UnitId"], ChargeAssertions.Json(attempt.Raw.UnitId!));
                ChargeAssertions.Equal(expected["Instance"]!["Source"], ChargeAssertions.Json(
                    ChargeAssertions.Identity(attempt.Raw.Source!)));
                ChargeAssertions.Equal(expected["Instance"]!["Value"],
                    ChargeAssertions.Json(attempt.Instance.Attributes[attempt.AttributeId].Value));
                Assert.Equal(expected["Instance"]!["Origin"]!.GetValue<string>(),
                    attempt.Instance.Attributes[attempt.AttributeId].Origin);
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
            ChargeAssertions.Equal(frozen[pair.PairIndex]!["Module"]!["TypeSource"],
                ChargeAssertions.Json(ChargeAssertions.Identity(pair.ModuleTypeSource)));
            ChargeAssertions.Equal(frozen[pair.PairIndex]!["Charge"]!["TypeSource"],
                ChargeAssertions.Json(ChargeAssertions.Identity(pair.ChargeTypeSource)));
        }
        foreach (var input in result.ValidatedInputs)
            Assert.Contains(result.Attempts, a => ReferenceEquals(a, input));
    }

    internal static int[][] OriginalOrder(string id, bool caracal)
    {
        if (id is "rifter-original" or "cpu-alone" or "explicit-second-group")
        {
            var keys = WeaponValidationAssertions.Turret;
            if (id == "explicit-second-group") keys[0] = 605;
            return [keys, keys, keys];
        }
        if (id == "caracal-original") return Enumerable.Repeat(WeaponValidationAssertions.Caracal, 5).ToArray();
        if (id == "group-missing") return [[]];
        if (id == "size-mismatch") return [[604, 128, 128]];
        return caracal ? [[604, 605]] : [[604]];
    }
}
