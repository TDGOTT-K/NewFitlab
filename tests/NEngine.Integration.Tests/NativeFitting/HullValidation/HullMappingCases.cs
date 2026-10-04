using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullValidation;

internal static class HullMappingCases
{
    internal static readonly string[] All = ["mapped-match", "mapped-mismatch", "mapped-no-dogma"];

    internal static JsonObject Request()
    {
        var request = JsonNode.Parse(HullCases.OriginalBytes())!.AsObject();
        var gyro = request["items"]!.AsArray().Single(i => i!["id"]!.GetValue<string>() == "gyro1")!.DeepClone();
        request["items"] = new JsonArray(gyro);
        return request;
    }

    internal static StaticDataFixture Files(string id, JsonArray changes, bool explicitValue = false)
    {
        Assert.Contains(id, All);
        var files = new StaticDataFixture();
        Change("dogmaAttributes", 161, row => { row["name"] = "canFitShipGroup1"; row["unitID"] = 115; });
        var volume = id == "mapped-match" ? 25 : 26;
        Change("types", 520, row => row["volume"] = volume);
        if (id == "mapped-no-dogma") Change("typeDogma", 520, _ => { }, remove: true);
        if (explicitValue) Change("typeDogma", 520, row =>
        {
            var values = row["dogmaAttributes"]!.AsArray();
            Assert.DoesNotContain(values, a => a!["attributeID"]!.GetValue<int>() == 161);
            values.Insert(1, new JsonObject { ["attributeID"] = 161, ["value"] = volume });
        });
        return files;

        void Change(string table, int key, Action<JsonObject> edit, bool remove = false)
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
                    if (row["_key"]!.GetValue<int>() != key) continue;
                    var before = row.DeepClone(); edit(row);
                    changes.Add(new JsonObject { ["File"] = path, ["Line"] = i + 1,
                        ["OriginalRecord"] = before, ["AlteredRecord"] = remove ? null : row.DeepClone() });
                    lines[i] = remove ? "" : row.ToJsonString(); changed = true; count++;
                }
                if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
            }
            Assert.True(count > 0);
        }
    }
}
