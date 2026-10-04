using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillHostReference;

internal sealed record SkillHostCase(string Id, bool Independent = false);

internal static class SkillHostCases
{
    internal static readonly SkillHostCase[] All =
    [
        new("skill-bad-pair"), new("skill-unsupported-pair"), new("skill-state-after"),
        new("skill-state-before"), new("skill-occupied"), new("skill-offline-rig"),
        new("skill-declaration"), new("skill-adapter"),
        new("skill-structure-after", true), new("skill-structure-before", true),
    ];

    internal static JsonObject Request(SkillHostCase c)
    {
        var request = SkillCases.Request("omitted");
        var items = request["items"]!.AsArray();
        var gyro = items[3]!;
        if (c.Id == "skill-bad-pair" || c.Independent) items[0]!["chargeTypeId"] = 209;
        if (c.Id.StartsWith("skill-state-", StringComparison.Ordinal))
        { gyro["active"] = true; gyro["overheated"] = true; }
        if (c.Id == "skill-occupied") items[1]!["slotIndex"] = 0;
        if (c.Id == "skill-offline-rig") items.Add(new JsonObject
        { ["id"] = "rig1", ["typeId"] = 31680, ["slotIndex"] = 0, ["online"] = false });
        if (c.Id == "skill-adapter") request["skills"]!.AsObject().Add("25718", 0);
        if (c.Independent) { gyro["online"] = false; gyro["active"] = true; }
        if (c.Id is "skill-state-before" or "skill-structure-before")
        { items.RemoveAt(3); items.Insert(0, gyro); }
        return request;
    }

    internal static StaticDataFixture Files(SkillHostCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        if (c.Id == "skill-unsupported-pair") Edit("typeDogma", 484, row =>
            row["dogmaEffects"]!.AsArray().Single(e => e!["effectID"]!.GetValue<int>() == 34)!
                ["isDefault"] = false);
        if (c.Id == "skill-declaration") Edit("dogmaEffects", 89, row =>
            row["modifierInfo"]![0]!["operation"] = 257);
        // Input-only candidates keep the original admission identity. Store provenance is separate.
        if (changes.Count != 0) files.Seal();
        return files;

        void Edit(string table, int id, Action<JsonObject> edit)
        {
            ChargeControls.Edit(files, changes, table, id, edit);
            foreach (var change in changes)
            {
                var path = change!["File"]!.GetValue<string>();
                var index = change["Line"]!.GetValue<int>() - 1;
                var original = new StaticDataFixture();
                change["OriginalRawLine"] = Encoding.UTF8.GetString(original.Content[path]).Split('\n')[index];
                change["AlteredRawLine"] = Encoding.UTF8.GetString(files.Content[path]).Split('\n')[index];
                Assert.True(JsonNode.DeepEquals(change["OriginalRecord"],
                    JsonNode.Parse(change["OriginalRawLine"]!.GetValue<string>())));
            }
        }
    }
}
