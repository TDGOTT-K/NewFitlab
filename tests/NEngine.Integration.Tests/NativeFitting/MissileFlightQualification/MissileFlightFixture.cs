using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightQualification;

internal static class MissileFlightFixture
{
    internal static StaticDataFixture Files(bool missile = true)
    {
        var files = FinalWeaponFixture.Files(missile);
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        foreach (var (id, unit) in new[] { (37, 11), (281, 101), (9, 113), (552, 1) })
        {
            var row = definitions.SingleOrDefault(a => a["_key"]!.GetValue<int>() == id);
            if (row is null) { row = InstanceFixture.Attribute(id, unit); definitions.Add(row); }
            else row["unitID"] = unit;
            if (id == 552) row["defaultValue"] = 100;
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        if (units.All(u => u["_key"]!.GetValue<int>() != 11))
            units.Add(new JsonObject { ["_key"] = 11, ["name"] = "flight speed" });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        Value(files, 30, 37, 10); Value(files, 30, 281, 2000); Value(files, 30, 9, 5);
        return files;
    }

    internal static EveOrdinaryQualificationPlan Plan(EffectFixture f)
        => Plan(f.Plan, f.Data);

    internal static EveOrdinaryQualificationPlan Plan(EveFitInstancePlan instances,
        NEngine.Admission.EveStaticData.AdmittedEveStaticData data)
    {
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(instances, data);
        Assert.True(app.Succeeded, app.Error?.ToString());
        var result = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(app, charge);
        Assert.Null(result.Error); return result.Plan!;
    }

    internal static JsonObject Request(string mode = "all")
    {
        var request = InstanceFixture.BasicRequest();
        request["items"] = new JsonArray(new[] { "z.9", "a.1", "m.10" }.Select((id, index) =>
            (JsonNode?)new JsonObject { ["id"] = id, ["typeId"] = 20,
                ["chargeTypeId"] = mode == "unloaded" || mode == "mixed" && index == 1 ? null : 30,
                ["online"] = mode != "offline" && (mode != "mixed" || index != 0),
                ["slotIndex"] = index }).ToArray());
        return request;
    }

    internal static void AssertPlan(EveOrdinaryQualificationPlan plan)
    {
        var expected = FinalWeaponAssertions.Prefix(plan).ToList();
        var offset = expected.Count; var flightIndex = 0;
        foreach (var final in plan.WeaponPlan!.Pairs)
        {
            Assert.Equal(offset, final.RootOffset);
            Assert.Equal(final.CompletedPair.Family == EveOrdinaryChargeFamily.ConventionalTurret ? 13 : 8,
                final.RootCount);
            foreach (var root in final.Roots)
            {
                Assert.Same(root.Root, plan.RootPlan.Roots[offset++]);
                expected.Add($"{root.Root.ItemId}/{root.Root.AttributeId}");
            }
            if (final.CompletedPair.Family == EveOrdinaryChargeFamily.ConventionalTurret) continue;
            var flight = plan.FlightPlan!.Pairs[flightIndex++];
            Assert.Same(final, flight.FinalPairPlan); Assert.Same(final.CompletedPair, flight.CompletedPair);
            Assert.Same(final.Pair, flight.Pair); Assert.Same(final.Installation, flight.Installation);
            Assert.Equal(offset, flight.RootOffset); Assert.Equal(4, flight.RootCount);
            Assert.Equal(new[] { (37, (int?)11), (281, (int?)101), (9, (int?)113), (552, (int?)1) },
                flight.Roots.Select(r => (r.Root.AttributeId, r.ExpectedUnit)));
            foreach (var root in flight.Roots)
            {
                Assert.Same(root.Root, plan.RootPlan.Roots[offset++]);
                Assert.Equal(final.Pair.Charge.Id, root.Root.ItemId);
                expected.Add($"{root.Root.ItemId}/{root.Root.AttributeId}");
            }
        }
        Assert.Equal(flightIndex, plan.FlightPlan!.Pairs.Count);
        Assert.Equal(offset, plan.RootPlan.Roots.Count);
        Assert.Equal(expected, plan.RootPlan.Roots.Select(r => $"{r.ItemId}/{r.AttributeId}"));
    }
}
