using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeValidation;

internal static class ChargeControls
{
    internal static readonly string[] Ids = ["matched-604-bad-605", "group-before-size",
        "module-before-charge-size", "second-pair-cross", "module-size-missing", "charge-size-missing",
        "size-unit", "signed-zero-size", "fractional-size", "fractional-group"];

    internal static (StaticDataFixture Files, JsonObject Request, JsonArray Changes) Create(string id)
    {
        var files = new StaticDataFixture();
        var request = ChargeCases.Request(ChargeCases.All[0]);
        var changes = new JsonArray();
        if (id == "matched-604-bad-605")
        {
            Edit(files, changes, "typeDogma", 484, r => r["dogmaAttributes"]!.AsArray().Add(
                new JsonObject { ["attributeID"] = 605, ["value"] = 83 }));
            Edit(files, changes, "dogmaAttributes", 605, r => r["unitID"] = 117);
        }
        if (id is "group-before-size" or "fractional-group")
            Edit(files, changes, "typeDogma", 484, r => Value(r, 604, id == "fractional-group" ? 83.5 : -1));
        if (id is "group-before-size" or "module-before-charge-size")
        {
            Edit(files, changes, "typeDogma", 484, r => Value(r, 128, -1));
            Edit(files, changes, "typeDogma", 178, r => Value(r, 128, -2));
        }
        if (id == "second-pair-cross") request["items"]![1]!["chargeTypeId"] = 209;
        if (id is "module-size-missing" or "charge-size-missing")
            Edit(files, changes, "typeDogma", id == "module-size-missing" ? 484 : 178, r =>
            {
                var a = r["dogmaAttributes"]!.AsArray();
                a.Remove(a.Single(v => v!["attributeID"]!.GetValue<int>() == 128));
            });
        if (id == "size-unit") Edit(files, changes, "dogmaAttributes", 128, r => r["unitID"] = 115);
        if (id is "signed-zero-size" or "fractional-size")
        {
            Edit(files, changes, "typeDogma", 484, r => Value(r, 128, id == "signed-zero-size" ? -0.0 : 1.5));
            Edit(files, changes, "typeDogma", 178, r => Value(r, 128, id == "signed-zero-size" ? 0.0 : 1.5));
        }
        return (files, request, changes);
    }

    internal static void Value(JsonObject row, int id, double value)
        => row["dogmaAttributes"]!.AsArray().Single(a => a!["attributeID"]!.GetValue<int>() == id)!["value"] = value;

    internal static void Edit(StaticDataFixture files, JsonArray changes, string table, int id,
        Action<JsonObject> edit)
    {
        var count = 0;
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (Path.GetFileNameWithoutExtension(path) != table) continue;
            var lines = Encoding.UTF8.GetString(files.Content[path]).Split('\n');
            var changed = false;
            for (var i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var row = JsonNode.Parse(lines[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != id) continue;
                var before = row.DeepClone(); edit(row);
                changes.Add(new JsonObject { ["File"] = path, ["Line"] = i + 1,
                    ["OriginalRecord"] = before, ["AlteredRecord"] = row.DeepClone() });
                lines[i] = row.ToJsonString(); changed = true; count++;
            }
            if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
        }
        Assert.True(count > 0, table + "/" + id);
    }
}
