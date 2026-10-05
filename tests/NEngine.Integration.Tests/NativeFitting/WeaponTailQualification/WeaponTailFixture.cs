using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.MissileFlightQualification;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;

internal static class WeaponTailFixture
{
    internal static StaticDataFixture Files(double selector = 1, bool missile = false,
        double capacity = 0.3, double volume = 0.1, double duration = 5000)
    {
        var files = MissileFlightFixture.Files(missile);
        if (!missile) ApplicationFixture.Group(files, 20, 55, 7);
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        foreach (var (id, unit) in new (int, int?)[] { (56, null), (38, 9), (161, 9), (1795, 101) })
        {
            var row = definitions.SingleOrDefault(a => a["_key"]!.GetValue<int>() == id);
            if (row is null) { row = InstanceFixture.Attribute(id, unit); definitions.Add(row); }
            else if (unit.HasValue) row["unitID"] = unit.Value;
            else row.Remove("unitID");
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        if (units.All(u => u["_key"]!.GetValue<int>() != 9))
            units.Add(new JsonObject { ["_key"] = 9, ["name"] = "m3" });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        Value(files, 20, 56, selector); Value(files, 20, 38, capacity);
        Value(files, 30, 161, volume); Value(files, 20, 1795, duration);
        Value(files, 10, 48, 1000);
        return files;
    }

    internal static EveOrdinaryQualificationPlan Plan(EffectFixture fixture) => Plan(fixture.Plan, fixture.Data);

    internal static EveOrdinaryQualificationPlan Plan(EveFitInstancePlan instances, AdmittedEveStaticData data)
    {
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(instances, data);
        Assert.True(app.Succeeded, app.Error?.ToString());
        var planning = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(app, charge);
        Assert.Null(planning.Error); Assert.NotNull(planning.Plan);
        Assert.Same(app, planning.Plan.Application); Assert.Same(instances, planning.Plan.InstancePlan);
        Assert.Same(charge, planning.Plan.WeaponPlan!.ChargeValidation);
        return planning.Plan;
    }

    internal static JsonObject Request(int count = 2)
    {
        var request = InstanceFixture.BasicRequest();
        request["items"] = new JsonArray(new[] { "z.gun.20", "a.gun.3" }.Take(count).Select((id, i) =>
            (JsonNode?)new JsonObject { ["id"] = id, ["typeId"] = 20, ["chargeTypeId"] = 30,
                ["online"] = true, ["slotIndex"] = i }).ToArray());
        return request;
    }

    internal static void SelectorEffect(StaticDataFixture files, double raw, double final)
    {
        Value(files, 20, 56, raw); Value(files, 20, 990002, final);
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        definitions.Add(InstanceFixture.Attribute(990002));
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        var effects = ApplicationFixture.Rows(files, "dogmaEffects");
        effects.Add(EffectFixture.Effect(990003,
            [EffectFixture.Modifier("itemID", "ItemModifier", 7, 990002, 56)]));
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        WeaponSourceFixture.Edit(files, "typeDogma", 20, row => row["dogmaEffects"]!.AsArray().Add(
            new JsonObject { ["effectID"] = 990003, ["isDefault"] = false }));
    }

    internal static void SecondModule(StaticDataFixture files, JsonObject request)
    {
        foreach (var table in new[] { "types", "typeDogma" })
        {
            var rows = ApplicationFixture.Rows(files, table);
            var row = rows.Single(r => r["_key"]!.GetValue<int>() == 20).DeepClone().AsObject();
            var previous = rows.SingleOrDefault(r => r["_key"]!.GetValue<int>() == 21);
            if (previous is not null) rows.Remove(previous);
            row["_key"] = 21; rows.Add(row); InstanceFixture.Rows(files, table, rows.ToArray());
        }
        request["items"]![1]!["typeId"] = 21;
    }
}
