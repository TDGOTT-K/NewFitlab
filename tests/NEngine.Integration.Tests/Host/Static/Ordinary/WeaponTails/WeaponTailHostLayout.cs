using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;

internal static class WeaponTailHostLayout
{
    // Expected candidates come from the request, admitted defaults and explicit instance attributes.
    internal static (string Key, int? Unit)[] Tail(JsonObject request, EveFitInstancePlan instances)
    {
        var roots = new List<(string Key, int? Unit)>();
        foreach (var item in request["items"]!.AsArray())
        {
            if (item!["chargeTypeId"] is null || item["online"]?.GetValue<bool>() == false) continue;
            var id = item["id"]!.GetValue<string>();
            var one = request.DeepClone().AsObject();
            one["items"] = new JsonArray(item.DeepClone());
            roots.AddRange(FinalWeaponAssertions.Tail(one, instances.Data));
            var module = instances.Instances.Single(i => i.Id == "module." + id);
            var charge = instances.Instances.Single(i => i.Id == "charge." + id);
            var dogma = instances.Data.TypeDogma.Single(d => d.Record.Id == module.TypeId);
            var turret = Assert.Single(dogma.Effects, e => e.IsDefault).EffectId == 34;
            if (!turret)
                roots.AddRange(new (string, int?)[] { ($"charge.{id}/37", 11), ($"charge.{id}/281", 101),
                    ($"charge.{id}/9", 113), ($"charge.{id}/552", 1) });
            if (module.GroupId == 53 || turret && module.GroupId is not (55 or 74 or 1986)
                || !module.Attributes.ContainsKey(38) || !charge.Attributes.ContainsKey(161)) continue;
            roots.AddRange(new (string, int?)[] { ($"module.{id}/56", null), ($"module.{id}/38", 9),
                ($"charge.{id}/161", 9), ($"module.{id}/1795", 101) });
        }
        return roots.ToArray();
    }

    internal static void Plan(EveOrdinaryQualificationPlan plan, EveOrdinaryChargeResult charge, JsonObject request)
    {
        var prefix = FinalWeaponAssertions.Prefix(plan);
        var tail = Tail(request, plan.InstancePlan);
        (string Key, int? Unit)[] suffix = [("pilot/352", null), ("ship/283", 9), ("ship/1271", 128),
            ("pilot/458", 1), ("ship/283", 9), ("ship/1271", 128)];
        Assert.Equal(prefix.Concat(tail.Select(t => t.Key)).Concat(suffix.Select(t => t.Key)),
            plan.RootPlan.Roots.Select(r => $"{r.ItemId}/{r.AttributeId}"));
        Assert.Equal(prefix.Length + tail.Length + 6, plan.RootPlan.Roots.Count);
        var weapons = Assert.IsType<EveOrdinaryWeaponQualificationPlan>(plan.WeaponPlan);
        Assert.Same(charge, weapons.ChargeValidation); Assert.Same(charge.Plan, plan.InstancePlan);
        var selected = charge.CompletedPairs.Where(p => p.Pair.Module.Online).ToArray();
        Assert.Equal(selected.Length, weapons.Pairs.Count);
        Assert.Equal(selected.Length, plan.TailPlan!.Pairs.Count);
        var ordinal = prefix.Length;
        var spans = new List<int>();
        for (var i = 0; i < selected.Length; i++)
        {
            var pair = weapons.Pairs[i]; var stage = plan.TailPlan.Pairs[i];
            Assert.Same(selected[i], pair.CompletedPair); Assert.Same(selected[i].Pair, pair.Pair);
            Assert.Same(pair, stage.PairPlan); Assert.Same(pair, stage.Precondition.PairPlan);
            Assert.Same(plan.Slots.Single(s => s.Origin.InstanceIndex == pair.Pair.ModuleInstanceIndex).Origin,
                pair.Installation);
            Assert.Same(pair.Pair.Module, pair.Installation.Module);
            Assert.Equal(pair.Pair.ModuleIndex, pair.Installation.ModuleIndex);
            Assert.Equal(ordinal, pair.RootOffset);
            var turret = pair.CompletedPair.Family == EveOrdinaryChargeFamily.ConventionalTurret;
            Assert.Equal(turret ? 13 : 8, pair.RootCount);
            Check(pair.Roots);
            if (!turret)
            {
                var flight = Assert.IsType<EveOrdinaryMissileFlightPairPlan>(stage.FlightPlan);
                Assert.Same(pair, flight.FinalPairPlan);
                Assert.Same(flight, plan.FlightPlan!.Pairs.Single(p => p.FinalPairPlan == pair));
                Assert.Equal(ordinal, flight.RootOffset); Assert.Equal(4, flight.RootCount);
                Check(flight.Roots);
            }
            else Assert.Null(stage.FlightPlan);
            Assert.Equal(ordinal, stage.RootOffset);
            var module = pair.Pair.Module; var loaded = pair.Pair.Charge;
            var selector = module.GroupId != 53 && (!turret || module.GroupId is 55 or 74 or 1986)
                && module.Attributes.ContainsKey(38) && loaded.Attributes.ContainsKey(161);
            Assert.Equal(selector ? 4 : 0, stage.RootCount);
            if (selector) spans.Add(ordinal);
            Check(stage.Roots);
        }
        Assert.Equal(prefix.Length + tail.Length, ordinal);
        for (var i = 0; i < suffix.Length; i++)
        {
            var root = plan.RootPlan.Roots[ordinal + i];
            Assert.Equal(suffix[i].Key, $"{root.ItemId}/{root.AttributeId}");
        }
        Assert.Equal(plan.RootPlan.Roots.Count, ordinal + 6);
        Assert.Equal(spans, plan.RootPlan.ReloadSpans.Select(s => s.SelectorOrdinal));
        ExplanationAssertions.ReadOnly(weapons.Pairs); ExplanationAssertions.ReadOnly(plan.TailPlan.Pairs);

        void Check(IReadOnlyList<EveOrdinaryWeaponRoot> actual)
        {
            foreach (var root in actual)
            {
                Assert.Equal(tail[ordinal - prefix.Length],
                    ($"{root.Root.ItemId}/{root.Root.AttributeId}", root.ExpectedUnit));
                Assert.Same(root.Root, plan.RootPlan.Roots[ordinal++]);
            }
            ExplanationAssertions.ReadOnly(actual);
        }
    }

    internal static void Actual(EveOrdinaryQualificationResult result, JsonNode? analysis)
    {
        var ordinals = new List<int>();
        var roots = result.Plan.RootPlan.Roots;
        for (var i = 0; i < roots.Count; i++)
        {
            ordinals.Add(i);
            if (analysis is null || !result.Plan.RootPlan.ReloadSpans.Any(s => s.SelectorOrdinal == i)) continue;
            var bits = analysis["Attributes"]![$"{roots[i].ItemId}/56"]!["Value"]!.GetValue<string>();
            if (bits != BitConverter.DoubleToInt64Bits(1).ToString("x16")) i += 3;
        }
        if (result.IsComplete) Assert.Equal(ordinals.Count, result.Reads.Count);
        Assert.Equal(ordinals.Take(result.Reads.Count), result.Reads.Select(r => r.PlanOrdinal ?? r.ReadIndex));
        for (var i = 0; i < result.Reads.Count; i++)
        {
            var read = result.Reads[i]; Assert.Equal(i, read.ReadIndex);
            Assert.Equal(roots[ordinals[i]].Key, read.Key);
        }
        foreach (var final in result.CompletedWeaponChecks) Stage(final.Reads, final.PairPlan.Roots);
        foreach (var flight in result.CompletedMissileFlights) Stage(flight.Reads, flight.PairPlan.Roots);
        foreach (var tail in result.CompletedWeaponTails)
        {
            Assert.Same(tail.Final, result.CompletedWeaponChecks.Single(f => f.PairPlan == tail.PairPlan));
            Assert.Equal(tail.TailPlan.RootCount == 0 ? 0 : tail.Reload is null ? 1 : 4, tail.Reads.Count);
            Stage(tail.Reads, tail.TailPlan.Roots.Take(tail.Reads.Count).ToArray());
        }

        void Stage(IReadOnlyList<EveNativeQualificationRead> reads, IReadOnlyList<EveOrdinaryWeaponRoot> candidates)
        {
            Assert.Equal(candidates.Select(r => r.Root.Key), reads.Select(r => r.Key));
            foreach (var read in reads) Assert.Same(result.Reads[read.ReadIndex], read);
            ExplanationAssertions.ReadOnly(reads);
        }
    }
}
