using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullReference;

internal sealed record HullCase(string Id, double? Group = null, double? Type = null,
    bool Rename = false, bool Offline = false, int? GroupUnit = null, int? TypeUnit = null,
    bool Reverse = false);

internal static class HullCases
{
    internal static readonly HullCase[] All =
    [
        new("original"), new("group-match", Group: 25), new("group-mismatch", Group: 26),
        new("type-match", Type: 587), new("type-mismatch", Type: 621),
        new("renamed-match", Type: 587, Rename: true), new("renamed-mismatch", Type: 621, Rename: true),
        new("or-match", Group: 26, Type: 587), new("all-mismatch", Group: 26, Type: 621),
        new("offline-mismatch", Group: 26, Type: 621, Offline: true),
        new("zero", Group: 0), new("negative", Group: -1), new("fraction", Group: 25.5),
        new("overflow", Group: 2147483648), new("group-unit", Group: 25, GroupUnit: 116),
        new("match-then-invalid", Group: 25, Type: 0), new("type-unit", Type: 587, TypeUnit: 115),
        new("reversed-mismatch", Group: 26, Type: 621, Reverse: true),
    ];

    internal static byte[] OriginalBytes() => ChargeCases.OriginalBytes(new ChargeCase("rifter-original"));
    internal static JsonObject Request(HullCase c)
    {
        var request = JsonNode.Parse(OriginalBytes())!.AsObject();
        var gyro = request["items"]!.AsArray().Single(i => i!["id"]!.GetValue<string>() == "gyro1")!;
        Assert.Equal(520, gyro["typeId"]!.GetValue<int>());
        Assert.Null(gyro["chargeTypeId"]);
        if (c.Offline) gyro["online"] = false;
        return request;
    }

    internal static StaticDataFixture Files(HullCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        if (c.Group.HasValue || c.Type.HasValue) Change("typeDogma", 520, row =>
        {
            var attributes = row["dogmaAttributes"]!.AsArray();
            Assert.DoesNotContain(attributes, a => a!["attributeID"]!.GetValue<int>() is 1298 or 1302);
            if (c.Reverse) { Append(1302, c.Type); Append(1298, c.Group); }
            else { Append(1298, c.Group); Append(1302, c.Type); }
            void Append(int id, double? value)
            {
                if (value.HasValue) attributes.Add(new JsonObject { ["attributeID"] = id, ["value"] = value.Value });
            }
        });
        if (c.Rename || c.TypeUnit.HasValue) Change("dogmaAttributes", 1302, row =>
        {
            if (c.Rename) row["name"] = "fitsToShipType";
            if (c.TypeUnit.HasValue) row["unitID"] = c.TypeUnit.Value;
        });
        if (c.GroupUnit.HasValue) Change("dogmaAttributes", 1298, row => row["unitID"] = c.GroupUnit.Value);
        return files;

        void Change(string table, int id, Action<JsonObject> edit)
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
            Assert.Equal(1, count);
        }
    }
}
