using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;

internal static class WeaponValidationAssertions
{
    internal static int[] Turret => [604, 128, 128, 51, 64, 114, 116, 117, 118];
    internal static int[] Missile => [604, 51, 114, 116, 117, 118];
    internal static int[] Caracal => [604, 605, 51, 114, 116, 117, 118];

    internal static int[][] ReferenceOrder(string id) => id switch
    {
        "rifter-original" => [Turret, Turret, Turret],
        "caracal-original" => Enumerable.Repeat(Caracal, 5).ToArray(),
        "caracal-cycle-zero" => [[604, 605, 51]],
        "rifter-multiplier-negative" => [[604, 128, 128, 51, 64]],
        "rifter-charge-em-negative" => [[604, 128, 128, 51, 64, 114]],
        _ => [[604, 128, 128, 51]],
    };

    internal static void Owned(EveOrdinaryChargeResult result, params int[][] order)
    {
        var plan = result.Plan;
        Assert.Equal(EveOrdinaryChargeScope.RawConventionalWeaponChargePairAndWeaponSources, result.Scope);
        ChargeAssertions.Pending(plan);
        var modules = plan.Instances.Where(i => i.CategoryId == 7).ToArray();
        var loaded = modules.Where(i => i.OtherId is not null).ToArray();
        var expected = new List<(int Pair, int Instance, int Attribute, int Unit)>();
        for (var pairIndex = 0; pairIndex < order.Length; pairIndex++)
        {
            var module = loaded[pairIndex];
            var moduleIndex = Index(plan, module.Id);
            var chargeIndex = Index(plan, module.OtherId!);
            var sizeSeen = false;
            foreach (var attribute in order[pairIndex])
            {
                var onCharge = attribute is 114 or 116 or 117 or 118 || attribute == 128 && sizeSeen;
                if (attribute == 128) sizeSeen = true;
                var unit = attribute switch { 51 => 101, 64 => 104, 128 => 117,
                    114 or 116 or 117 or 118 => 113, _ => 115 };
                expected.Add((pairIndex, onCharge ? chargeIndex : moduleIndex, attribute, unit));
            }
        }
        Assert.Equal(expected.Count, result.Attempts.Count);
        Assert.Equal(expected, result.Attempts.Select(a =>
            (a.Pair.PairIndex, a.InstanceIndex, a.AttributeId, a.ExpectedUnit)));
        var pairs = result.CompletedPairs.Select(c => c.Pair)
            .Concat(result.Failure is { } f ? [f.Pair] : Array.Empty<EveOrdinaryChargePair>()).ToArray();
        Assert.Equal(Enumerable.Range(0, pairs.Length), pairs.Select(p => p.PairIndex));
        foreach (var pair in pairs)
        {
            Assert.Same(loaded[pair.PairIndex], pair.Module);
            Assert.Equal(Array.IndexOf(modules, pair.Module), pair.ModuleIndex);
            Assert.Equal(Index(plan, pair.Module.Id), pair.ModuleInstanceIndex);
            Assert.Equal(Index(plan, pair.Module.OtherId!), pair.ChargeInstanceIndex);
            Assert.Same(plan.Instances[pair.ModuleInstanceIndex], pair.Module);
            Assert.Same(plan.Instances[pair.ChargeInstanceIndex], pair.Charge);
            Assert.Equal(pair.Charge.Id, pair.Module.OtherId); Assert.Equal(pair.Module.Id, pair.Charge.OtherId);
            Assert.Same(pair.Module.TypeSource, pair.ModuleTypeSource);
            Assert.Same(pair.Charge.TypeSource, pair.ChargeTypeSource);
            Assert.Same(plan.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == pair.Module.TypeId), pair.ModuleDogma);
            Assert.Same(plan.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == pair.Charge.TypeId), pair.ChargeDogma);
        }
        foreach (var complete in result.CompletedPairs)
        {
            var pair = complete.Pair;
            var turret = pair.ModuleDogma!.Effects.Single(e => e.IsDefault).EffectId == 34;
            Assert.Equal(turret ? EveOrdinaryChargeFamily.ConventionalTurret : EveOrdinaryChargeFamily.Missile,
                complete.Family);
            var tail = turret ? new[] { 51, 64, 114, 116, 117, 118 } : [51, 114, 116, 117, 118];
            Assert.Equal(tail, order[pair.PairIndex].TakeLast(tail.Length));
        }
        var validated = new List<EveOrdinaryChargeAttempt>();
        foreach (var a in result.Attempts)
        {
            Assert.Same(pairs[a.Pair.PairIndex], a.Pair);
            Assert.Same(plan.Instances[a.InstanceIndex], a.Instance);
            Assert.Same(a.AttributeId is 114 or 116 or 117 or 118
                || a.AttributeId == 128 && a.InstanceIndex == a.Pair.ChargeInstanceIndex
                ? a.Pair.Charge : a.Pair.Module, a.Instance);
            var raw = plan.Data.Attribute(a.Instance.TypeId, a.AttributeId);
            Assert.Equal(raw.Status, a.Raw.Status); Assert.Equal(raw.Origin, a.Raw.Origin);
            Assert.Equal(raw.UnitId, a.Raw.UnitId); Assert.Same(raw.Source, a.Raw.Source);
            StaticDataFixture.Bits(raw.Value, a.Raw.Value);
            Assert.Same(plan.Definitions.SingleOrDefault(d => d.Record.Id == a.AttributeId), a.Definition);
            if (a.Raw.Status == EveAttributeValueStatus.Available)
            {
                var value = a.Instance.Attributes[a.AttributeId];
                StaticDataFixture.Bits(a.Raw.Value, value.Value); Assert.Same(a.Raw.Source, value.Source);
                Assert.Equal($"typeDogma:{a.Instance.TypeId}:{a.AttributeId}", value.Origin);
                Assert.Equal(EveAttributeValueOrigin.Explicit, a.Raw.Origin);
            }
            else { Assert.Null(a.Raw.Value); Assert.Null(a.Raw.Source); }
            if (raw.Status == EveAttributeValueStatus.Available && raw.UnitId == a.ExpectedUnit && raw.Value >= 0)
                validated.Add(a);
        }
        Assert.Equal(validated.Count, result.ValidatedInputs.Count);
        for (var i = 0; i < validated.Count; i++) Assert.Same(validated[i], result.ValidatedInputs[i]);
        if (result.Failure?.Attempt is { } attempt) Assert.Same(result.Attempts[^1], attempt);
        Assert.Throws<NotSupportedException>(() => ((IList<EveOrdinaryChargeAttempt>)result.Attempts).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveOrdinaryChargeAttempt>)result.ValidatedInputs).Clear());
        Assert.Throws<NotSupportedException>(() =>
            ((IList<EveOrdinaryChargeCompletedPair>)result.CompletedPairs).Clear());
    }

    internal static void Frozen(JsonNode expected, WeaponFixture fixture, byte[] input, JsonArray changes,
        EveOrdinaryChargeResult result, string id)
    {
        Assert.Same(fixture.Data, result.Plan.Data);
        Assert.Equal(expected["InputSha256"]!.GetValue<string>(), StaticDataFixture.Hash(input));
        Assert.Equal(expected["InputSha256"]!.GetValue<string>(), result.Plan.InputSha256);
        Assert.Equal(expected["SubsetSha256"]!.GetValue<string>(), result.Plan.SubsetSha256);
        Assert.Equal(expected["SourceManifestSha256"]!.GetValue<string>(), result.Plan.SourceManifestSha256);
        HullJson.Equal(expected["Binding"], ChargeAssertions.Json(result.Plan.Binding), "binding");
        HullJson.Equal(expected["Changes"], changes, "derived-records");
        var request = Wire.Parse<EveFitRequest>(System.Text.Encoding.UTF8.GetString(input));
        HullJson.Equal(expected["Sources"], ChargeAssertions.Json(WeaponSources.Read(fixture, request)), "sources");
        Owned(result, ReferenceOrder(id));
        ChargeAssertions.Failure(expected["BaselineFailure"], result);
        ChargeAssertions.Failure(expected["AnalyzeFailure"], result);
        foreach (var a in result.Attempts)
        {
            var source = expected["Sources"]![a.Pair.PairIndex]![ReferenceEquals(a.Instance, a.Pair.Module)
                ? "Module" : "Charge"]!;
            HullJson.Equal(source["TypeSource"], ChargeAssertions.Json(a.Instance.TypeSource!), "type");
            var value = source["Attributes"]!.AsArray().Single(v =>
                v!["AttributeId"]!.GetValue<int>() == a.AttributeId)!;
            HullJson.Equal(value["Definition"], ChargeAssertions.Json(a.Definition!), "definition");
            HullJson.Equal(value["Instance"], ChargeAssertions.Json(a.Instance.Attributes[a.AttributeId]), "instance");
            Assert.Equal(value["Raw"]!["Value"]!.GetValue<string>(),
                ChargeAssertions.Json(a.Raw.Value!).GetValue<string>());
            Assert.Equal(value["Raw"]!["UnitId"]!.GetValue<int>(), a.Raw.UnitId);
            Assert.Equal(value["Raw"]!["TypeId"]!.GetValue<int>(), a.Instance.TypeId);
            Assert.Equal("explicit_type_attribute", value["Raw"]!["Origin"]!.GetValue<string>());
            Assert.Equal("typeDogma", value["Raw"]!["SourceTable"]!.GetValue<string>());
            HullJson.Equal(value["Raw"], ChargeAssertions.Json(
                fixture.Store.Attribute(a.Instance.TypeId, a.AttributeId)), "store-value");
            Assert.Equal(result.Plan.Binding.BuildNumber, value["Raw"]!["BuildNumber"]!.GetValue<int>());
            Assert.Equal(a.Definition!.Name, value["Raw"]!["Name"]!.GetValue<string>());
            HullJson.Equal(source["DogmaRecord"], ChargeAssertions.Json(a.Raw.Source!), "dogma-source");
        }
    }

    private static int Index(EveFitInstancePlan plan, string id)
        => plan.Instances.Select((instance, index) => (instance, index)).Single(p => p.instance.Id == id).index;
}
