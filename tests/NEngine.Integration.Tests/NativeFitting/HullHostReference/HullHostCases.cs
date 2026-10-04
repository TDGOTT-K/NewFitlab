using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullHostReference;

internal sealed record HullHostCase(string Id, int Group, bool Independent = false);

internal static class HullHostCases
{
    internal static readonly HullHostCase[] All =
    [
        new("hull-bad-pair", 26), new("hull-state", 26), new("hull-skill", 26),
        new("hull-installation", 26), new("source-pair-after", 0), new("source-pair-before", 0),
        new("source-diagnostics", 0), new("source-structure-after", 0, true),
        new("source-structure-before", 0, true),
    ];

    internal static JsonObject Original() => JsonNode.Parse(HullCases.OriginalBytes())!.AsObject();
    internal static JsonObject Request(HullHostCase c)
    {
        var request = Original();
        var items = request["items"]!.AsArray();
        var gyro = items.Single(i => i!["id"]!.GetValue<string>() == "gyro1")!;
        var gun = items.Single(i => i!["id"]!.GetValue<string>() == "gun1")!;
        if (c.Id is "hull-bad-pair" or "source-pair-after" or "source-pair-before")
            gun["chargeTypeId"] = 209;
        if (c.Id is "hull-state" or "source-diagnostics")
        { gyro["active"] = true; gyro["overheated"] = true; }
        if (c.Id is "hull-skill" or "source-diagnostics") request["skills"]!.AsObject().Remove("3318");
        if (c.Id is "hull-installation" or "source-diagnostics")
        {
            items.Single(i => i!["id"]!.GetValue<string>() == "gun2")!["slotIndex"] = 0;
            items.Add(new JsonObject { ["id"] = "rig1", ["typeId"] = 31680,
                ["slotIndex"] = 0, ["online"] = false });
        }
        if (c.Independent) { gun["online"] = false; gun["active"] = true; }
        if (c.Id is "hull-bad-pair" or "source-pair-before" or "source-structure-before")
        { items.Remove(gyro); items.Insert(0, gyro); }
        return request;
    }

    internal static StaticDataFixture Files(HullHostCase c, JsonArray changes)
    {
        // Reuse the accepted all-occurrences hull edit, then bind exact old/new source lines.
        var original = new StaticDataFixture();
        var files = HullCases.Files(new(c.Id, Group: c.Group), changes);
        Assert.NotEmpty(changes);
        foreach (var change in changes)
        {
            var path = change!["File"]!.GetValue<string>();
            var line = change["Line"]!.GetValue<int>() - 1;
            change["OriginalRawLine"] = Encoding.UTF8.GetString(original.Content[path]).Split('\n')[line];
            change["AlteredRawLine"] = Encoding.UTF8.GetString(files.Content[path]).Split('\n')[line];
        }
        files.Seal();
        return files;
    }
}
