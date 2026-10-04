using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;

internal static class WeaponSourceFixture
{
    internal static StaticDataFixture Create(bool missile = false)
        => Complete(ChargeStructureFixture.Files(defaults: missile ? [101] : [34]), 20, 30, !missile);

    internal static StaticDataFixture Complete(StaticDataFixture files, int module, int charge, bool turret)
    {
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        foreach (var (id, unit) in new[] { (51, 101), (64, 104), (114, 113), (116, 113), (117, 113), (118, 113) })
        {
            if (!turret && id == 64) continue;
            var row = definitions.SingleOrDefault(a => a["_key"]!.GetValue<int>() == id);
            if (row is null) { row = InstanceFixture.Attribute(id, unit); definitions.Add(row); }
            else row["unitID"] = unit;
        }
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        foreach (var id in new[] { 101, 104, 113 })
            if (units.All(u => u["_key"]!.GetValue<int>() != id))
                units.Add(new JsonObject { ["_key"] = id, ["name"] = "Source unit " + id });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        Add(module, 51, 1000);
        if (turret) Add(module, 64, 1);
        foreach (var id in new[] { 114, 116, 117, 118 }) Add(charge, id, 0);
        return files;

        void Add(int type, int id, double value)
        {
            var rows = ApplicationFixture.Rows(files, "typeDogma");
            var values = rows.Single(r => r["_key"]!.GetValue<int>() == type)["dogmaAttributes"]!.AsArray();
            if (values.All(v => v!["attributeID"]!.GetValue<int>() != id))
                values.Add(new JsonObject { ["attributeID"] = id, ["value"] = value });
            InstanceFixture.Rows(files, "typeDogma", rows.ToArray());
        }
    }

    internal static void Value(StaticDataFixture files, int type, int id, double value)
        => Edit(files, "typeDogma", type, r => ChargeControls.Value(r, id, value));

    internal static void Unit(StaticDataFixture files, int id, int unit)
        => Edit(files, "dogmaAttributes", id, r => r["unitID"] = unit);

    internal static void DropValue(StaticDataFixture files, int type, int id)
        => Edit(files, "typeDogma", type, r =>
        {
            var values = r["dogmaAttributes"]!.AsArray();
            values.Remove(values.Single(v => v!["attributeID"]!.GetValue<int>() == id));
        });

    internal static void DropDefinition(StaticDataFixture files, int id)
    {
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        definitions.Remove(definitions.Single(a => a["_key"]!.GetValue<int>() == id));
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
    }

    internal static void Edit(StaticDataFixture files, string table, int id, Action<JsonObject> change)
    {
        var rows = ApplicationFixture.Rows(files, table);
        change(rows.Single(r => r["_key"]!.GetValue<int>() == id));
        InstanceFixture.Rows(files, table, rows.ToArray());
    }

    internal static EveFitInstancePlan Plan(StaticDataFixture files, JsonObject? request = null)
    {
        files.Seal();
        var r = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request ?? InstanceFixture.BasicRequest()),
            files.Admit());
        Assert.Null(r.Error); return Assert.IsType<EveFitInstancePlan>(r.Plan);
    }
}
