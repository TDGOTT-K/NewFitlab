using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;

internal static class FinalWeaponAssertions
{
    internal static JsonNode Frozen(string id) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(
        StaticDataFixture.Root, "tests/NEngine.Integration.Tests/NativeFitting/FinalWeaponReference",
        id + ".json")))!;

    // Independent contract layout from original request and admitted default-effect metadata.
    internal static (string Key, int? Unit)[] Tail(JsonObject request, AdmittedEveStaticData data)
    {
        var roots = new List<(string, int?)>();
        foreach (var item in request["items"]!.AsArray())
        {
            if (item!["chargeTypeId"] is null || item["online"]?.GetValue<bool>() == false) continue;
            var id = item["id"]!.GetValue<string>();
            var dogma = data.TypeDogma.Single(d => d.Record.Id == item["typeId"]!.GetValue<int>());
            var turret = Assert.Single(dogma.Effects, e => e.IsDefault).EffectId == 34;
            foreach (var damage in new[] { 114, 116, 117, 118 })
            {
                roots.Add(($"charge.{id}/{damage}", 113));
                if (turret) roots.Add(($"module.{id}/64", 104));
            }
            roots.Add(($"module.{id}/51", 101));
            if (turret) roots.AddRange(new (string, int?)[]
                { ($"module.{id}/54", 1), ($"module.{id}/160", null),
                    ($"module.{id}/620", 1), ($"module.{id}/158", 1) });
            else roots.AddRange(new (string, int?)[]
                { ($"charge.{id}/654", 1), ($"charge.{id}/653", 10), ($"charge.{id}/1353", null) });
        }
        return roots.ToArray();
    }

    internal static string[] Prefix(EveOrdinaryQualificationPlan plan)
    {
        var keys = new List<string>();
        foreach (var slot in plan.Slots)
        {
            keys.Add("ship/" + slot.CapacityAttributeId);
            if (slot.Slot != EveInstallationSlot.Rig) continue;
            keys.Add("ship/" + plan.RigSize!.Record.Id);
            keys.Add(slot.Origin.Module.Id + "/" + plan.RigSize.Record.Id);
        }
        if (plan.GroupPlan is { } groups)
        {
            keys.AddRange(["ship/101", "ship/102"]);
            foreach (var group in groups.Groups)
                foreach (var range in group.Ranges)
                    keys.AddRange(range.Members.Select(m => m.Module.Id + "/" + range.AttributeId));
        }
        keys.AddRange(["ship/49", "ship/48", "ship/15", "ship/11"]);
        keys.AddRange(plan.Slots.Where(s => s.Slot == EveInstallationSlot.Rig)
            .Select(s => s.Origin.Module.Id + "/1153"));
        keys.Add("ship/1132");
        return keys.ToArray();
    }

    internal static void Plan(EveOrdinaryQualificationPlan plan, EveOrdinaryChargeResult charge, JsonObject request)
    {
        var weapons = Assert.IsType<EveOrdinaryWeaponQualificationPlan>(plan.WeaponPlan);
        Assert.Same(charge, weapons.ChargeValidation); Assert.Same(charge.Plan, plan.InstancePlan);
        var prefix = Prefix(plan); var tail = Tail(request, plan.InstancePlan.Data);
        Assert.Equal(prefix.Concat(tail.Select(t => t.Key)),
            plan.RootPlan.Roots.Select(r => $"{r.ItemId}/{r.AttributeId}"));
        Assert.Equal(prefix.Length + tail.Length, plan.RootPlan.Roots.Count);
        var selected = charge.CompletedPairs.Where(p => p.Pair.Module.Online).ToArray();
        Assert.Equal(selected.Length, weapons.Pairs.Count);
        var offset = prefix.Length;
        for (var i = 0; i < selected.Length; i++)
        {
            var p = weapons.Pairs[i];
            Assert.Same(selected[i], p.CompletedPair); Assert.Same(selected[i].Pair, p.Pair);
            Assert.Same(plan.Slots.Single(s => s.Origin.InstanceIndex == p.Pair.ModuleInstanceIndex).Origin,
                p.Installation);
            Assert.Same(p.Pair.Module, p.Installation.Module);
            Assert.Equal(p.Pair.ModuleIndex, p.Installation.ModuleIndex);
            Assert.Equal(offset, p.RootOffset);
            var count = p.CompletedPair.Family == EveOrdinaryChargeFamily.ConventionalTurret ? 13 : 8;
            Assert.Equal(count, p.RootCount);
            Assert.Equal(tail.Skip(offset - prefix.Length).Take(count),
                p.Roots.Select(r => ($"{r.Root.ItemId}/{r.Root.AttributeId}", r.ExpectedUnit)));
            foreach (var root in p.Roots) Assert.Same(root.Root, plan.RootPlan.Roots[offset++]);
            ExplanationAssertions.ReadOnly(p.Roots);
        }
        Assert.Equal(plan.RootPlan.Roots.Count, offset); ExplanationAssertions.ReadOnly(weapons.Pairs);
    }

    internal static void Outcome(JsonNode expected, EveOrdinaryQualificationResult result)
    {
        Assert.Equal(2, (int)result.Scope);
        if (expected["AnalyzeFailure"] is { } error)
        {
            Assert.Null(expected["Analysis"]); Assert.Null(expected["Compile"]);
            Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
            Assert.Empty(result.CompletedWeaponChecks);
            var f = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
            Equal(error, Serialize(new { f.Code, f.Message, f.Details, f.Issues }));
            Equal(expected["CompileFailure"], Serialize(new { f.Code, f.Message, f.Details, f.Issues }));
            Assert.NotNull(f.WeaponContext); Assert.Null(f.Attempt); Assert.Null(f.ReadIndex);
            var first = result.Plan.WeaponPlan!.Pairs[0];
            Assert.Same(first.Pair, f.WeaponContext.Pair);
            var count = f.Code == "EVE_WEAPON_VALUE" ? 5 : first.RootCount;
            Assert.Equal(first.RootOffset + count, result.Reads.Count);
            Assert.Equal(5, result.Resources.Count);
            return;
        }
        Assert.True(result.IsComplete); Assert.True(result.PermitsUserReads); Assert.Null(result.Failure);
        var weapons = expected["Analysis"]!["Weapons"]!.AsObject();
        Assert.Equal(weapons.Count, result.CompletedWeaponChecks.Count);
        Assert.Equal(weapons.Select(p => p.Key), result.CompletedWeaponChecks.Select(p => p.Installation.InstanceId));
        foreach (var actual in result.CompletedWeaponChecks)
        {
            var row = weapons[actual.Installation.InstanceId]!;
            Bits(row["CycleSeconds"], actual.CycleSeconds); Bits(row["VolleyDamage"], actual.VolleyDamage);
            var names = new[] { "em", "explosive", "kinetic", "thermal" };
            for (var i = 0; i < names.Length; i++) Bits(row["Components"]![names[i]], actual.Components[i]);
            if (actual.Turret is { } t)
            {
                Assert.Null(actual.Missile);
                Bits(row["Turret"]!["OptimalMeters"], t.OptimalRange);
                var settings = row["Turret"]!["Settings"]!;
                Bits(settings["Tracking"], t.Tracking);
                Bits(settings["SignatureResolutionMeters"], t.SignatureResolution);
                Bits(settings["FalloffMeters"], t.Falloff);
            }
            else
            {
                var m = Assert.IsType<EveOrdinaryMissileParameters>(actual.Missile);
                var settings = row["MissileApplication"]!;
                Bits(settings["ExplosionRadiusMeters"], m.ExplosionRadius);
                Bits(settings["ExplosionVelocityMetersPerSecond"], m.ExplosionVelocity);
                Bits(settings["ReductionExponent"], m.DamageReductionFactor);
            }
            Assert.Same(actual.PairPlan.CompletedPair, actual.CompletedPair);
            Assert.Same(actual.PairPlan.Installation, actual.Installation);
            Assert.Equal(actual.PairPlan.RootCount, actual.Reads.Count);
            for (var i = 0; i < actual.Reads.Count; i++)
                Assert.Same(result.Reads[actual.PairPlan.RootOffset + i], actual.Reads[i]);
            ExplanationAssertions.ReadOnly(actual.Reads); ExplanationAssertions.ReadOnly(actual.Components);
        }
        Assert.Equal(result.Plan.RootPlan.Roots.Count, result.Reads.Count);
        ExplanationAssertions.ReadOnly(result.CompletedWeaponChecks);
    }

    internal static void Sources(EveOrdinaryQualificationResult result, AdmittedEveNativeQuery query,
        JsonNode? analysis, EveNativeQueryExplanation? explanation = null)
    {
        foreach (var read in result.Reads)
        {
            Assert.Same(query.InstancePlan.Instances.Single(i => i.Id == read.Key.Item), read.Source.Item);
            Assert.Same(query.InstancePlan.Definitions.Single(d => d.Record.Id == read.Key.Attribute),
                read.Source.Definition);
            var source = read.Source; var definition = source.Definition;
            Assert.Same(definition.UnitId is int unit
                ? query.InstancePlan.Data.Units.Single(u => u.Record.Id == unit) : null, source.Unit);
            source.Item.Attributes.TryGetValue(read.Key.Attribute, out var value);
            Assert.Same(value, source.ExplicitValue);
            Assert.Equal(value?.Origin ?? (definition.DefaultValue.HasValue ? "declared_dogma_default" : null),
                source.Origin);
            Assert.Same(value?.Source ?? (definition.DefaultValue.HasValue ? definition.Record : null),
                source.BaseSource);
            foreach (var modifier in source.Modifiers)
            {
                Assert.Same(query.Expansions[modifier.SelectionIndex].Edges.Single(e => e.Id == modifier.Edge.Id),
                    modifier.Edge);
                Assert.Same(query.Selections[modifier.SelectionIndex], modifier.Selection);
                Assert.Same(query.Expansions[modifier.SelectionIndex].EffectSource, modifier.EffectSource);
            }
            if (analysis is not null)
            {
                var trace = analysis["Attributes"]![$"{read.Key.Item}/{read.Key.Attribute}"]!;
                Bits(trace["Value"], read.Value!.Value);
                Equal(trace["UnitId"], Serialize(definition.UnitId));
                Assert.Equal(trace["Name"]!.GetValue<string>(), definition.Name);
                Assert.Equal(trace["Origin"]?.GetValue<string>(), source.Origin);
                Bits(trace["BaseValue"], value?.Value ?? definition.DefaultValue!.Value);
                var steps = trace["Steps"]!.AsArray().Where(s =>
                    !s!["ModifierId"]!.GetValue<string>().StartsWith("attribute-bound:", StringComparison.Ordinal));
                Assert.Equal(steps.Select(s => s!["ModifierId"]!.GetValue<string>()).Order(StringComparer.Ordinal),
                    source.Modifiers.Select(m => m.Edge.Id).Order(StringComparer.Ordinal));
                foreach (var modifier in source.Modifiers)
                {
                    var step = Assert.Single(steps, s => s!["ModifierId"]!.GetValue<string>() == modifier.Edge.Id)!;
                    Assert.Equal(step["SourceId"]!.GetValue<string>(), modifier.Edge.SourceId);
                    Assert.Equal(step["EffectId"]!.GetValue<int>(), modifier.Edge.EffectId);
                    Assert.Equal(step["Operation"]!.GetValue<int>(), modifier.Edge.Operation);
                    if (step["Formula"] is { } formula)
                    {
                        var actual = Assert.IsType<AttributeFormula>(modifier.Edge.Formula);
                        Assert.Equal("reference", formula["Operation"]!.GetValue<string>());
                        Assert.Equal(FormulaOp.Slot, actual.Operation);
                        Assert.Null(formula["Constant"]); Assert.Null(actual.Constant);
                        Assert.Equal(formula["ItemId"]!.GetValue<string>(), actual.Reference!.Value.Item);
                        Assert.Equal(formula["AttributeId"]!.GetValue<int>(), actual.Reference.Value.Attribute);
                        Assert.Equal(formula["RequirePositive"]!.GetValue<bool>(), actual.RequirePositive);
                        Assert.Empty(formula["Arguments"]!.AsArray()); Assert.Null(actual.Arguments);
                    }
                    else Assert.Null(modifier.Edge.Formula);
                    if (explanation is null) continue;
                    var action = Assert.Single(explanation.Events, e => e.Key == read.Key
                        && e.ReplayEvent.Kind == AttributeReplayKind.Apply && e.Modifier?.Edge.Id == modifier.Edge.Id);
                    Bits(step["SourceValue"], action.ReplayEvent.Operand!.Value);
                    Bits(step["Penalty"], action.ReplayEvent.Penalty!.Value);
                    Bits(step["Before"], action.ReplayEvent.Input!.Value);
                    Bits(step["After"], action.ReplayEvent.Result!.Value);
                }
            }
            if (explanation is null) continue;
            var slot = explanation.Slots.Single(s => s.Key == read.Key);
            Assert.Equal(read.Slot, slot.ReplaySlot.Slot);
            Assert.Equal(read.ValueBits, slot.ReplaySlot.Value is double v ? BitConverter.DoubleToInt64Bits(v) : null);
            Assert.Same(slot.Item, source.Item); Assert.Same(slot.Definition, definition);
            Assert.Same(slot.ExplicitValue, value); Assert.Same(slot.BaseSource, source.BaseSource);
            foreach (var action in explanation.Events.Where(e => e.Key == read.Key && e.Modifier is not null))
                Assert.Same(source.Modifiers.Single(m => m.Edge.Id == action.Modifier!.Edge.Id), action.Modifier);
            Assert.Single(explanation.Events, e => e.ReplayEvent.Slot == read.Slot
                && e.ReplayEvent.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(explanation.Events, e => e.ReplayEvent.Slot == read.Slot
                && e.ReplayEvent.Kind == AttributeReplayKind.SlotEnd);
        }
    }

    private static void Bits(JsonNode? expected, double actual)
        => Assert.Equal(expected!.GetValue<string>(), BitConverter.DoubleToInt64Bits(actual).ToString("x16"));
}
