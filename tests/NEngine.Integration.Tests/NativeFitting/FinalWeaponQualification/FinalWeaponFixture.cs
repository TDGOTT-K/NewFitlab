using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;

internal static class FinalWeaponFixture
{
    internal static StaticDataFixture Files(bool missile = false)
    {
        var files = NumericFixture.Complete(WeaponSourceFixture.Create(missile));
        var effects = ApplicationFixture.Rows(files, "dogmaEffects");
        foreach (var effect in effects.Where(e => e["_key"]!.GetValue<int>() is 34 or 101))
            effect["effectCategoryID"] = 1;
        effects.Add(EffectFixture.Effect(12, []));
        effects.Add(EffectFixture.Effect(16, []));
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        WeaponSourceFixture.Edit(files, "typeDogma", 20,
            row => row["dogmaEffects"]!.AsArray().Add(new JsonObject { ["effectID"] = 12, ["isDefault"] = false }));
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        var pilotDamage = definitions.SingleOrDefault(a => a["_key"]!.GetValue<int>() == 212);
        if (pilotDamage is null) { pilotDamage = InstanceFixture.Attribute(212); definitions.Add(pilotDamage); }
        pilotDamage["defaultValue"] = 1;
        foreach (var (id, unit) in new (int, int?)[]
            { (54, 1), (160, null), (620, 1), (158, 1), (654, 1), (653, 10), (1353, null) })
        {
            var row = definitions.SingleOrDefault(a => a["_key"]!.GetValue<int>() == id);
            if (row is null) { row = InstanceFixture.Attribute(id, unit); definitions.Add(row); }
            else if (unit.HasValue) row["unitID"] = unit.Value;
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        if (units.All(u => u["_key"]!.GetValue<int>() != 10))
            units.Add(new JsonObject { ["_key"] = 10, ["name"] = "m/s" });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        foreach (var id in new[] { 54, 160, 620, 158 })
            NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 20, id, 1);
        foreach (var id in new[] { 654, 653, 1353 })
            NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture.Value(files, 30, id, 1);
        WeaponSourceFixture.Value(files, 30, 116, 1);
        return files;
    }

    internal static EveOrdinaryQualificationPlan Plan(EffectFixture f)
    {
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(f.Plan);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        Assert.True(app.Succeeded, app.Error?.ToString());
        var planning = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(app, charge);
        Assert.Null(planning.Error); return planning.Plan!;
    }

    // Local session invariant: bound changes final graph values while the original raw Scope1 stays valid.
    internal static void Bound(StaticDataFixture files, int target, double? value, bool cycle = false)
    {
        const int bound = 990001;
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        var row = InstanceFixture.Attribute(bound);
        if (value.HasValue) row["defaultValue"] = value.Value;
        if (cycle) row["maxAttributeID"] = bound;
        definitions.Add(row); InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        WeaponSourceFixture.Edit(files, "dogmaAttributes", target, r => r["maxAttributeID"] = bound);
    }
}
