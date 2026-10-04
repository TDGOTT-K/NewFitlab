using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeHostReference;

internal sealed record HostCase(string Id, bool Independent = false);

internal static class HostCases
{
    internal static readonly HostCase[] All =
    [
        new("no-charge"), new("offline-legal"),
        new("same-state-legal"), new("same-state-bad"),
        new("gyro-before-bad"), new("gyro-after-bad"),
        new("occupied-legal"), new("occupied-bad"),
        new("two-bad-forward"), new("two-bad-reverse"),
        new("structure-before-bad", true), new("structure-after-bad", true),
    ];

    internal static JsonObject Original() => ChargeCases.Original(new("rifter-original"));
    internal static byte[] OriginalBytes() => ChargeCases.OriginalBytes(new("rifter-original"));

    internal static JsonObject Request(HostCase c)
    {
        var request = Original();
        var items = request["items"]!.AsArray();
        var gun1 = items[0]!;
        var gyro = items[3]!;
        if (c.Id == "no-charge")
            foreach (var item in items) item!["chargeTypeId"] = null;
        if (c.Id == "offline-legal") gun1["online"] = false;
        if (c.Id.StartsWith("same-state", StringComparison.Ordinal)) gun1["overheated"] = true;
        if (c.Id.Contains("bad", StringComparison.Ordinal)) gun1["chargeTypeId"] = 209;
        if (c.Id.StartsWith("gyro-", StringComparison.Ordinal))
        { gyro["active"] = true; gyro["overheated"] = true; }
        if (c.Id.StartsWith("occupied-", StringComparison.Ordinal)) items[1]!["slotIndex"] = 0;
        if (c.Independent) { gyro["online"] = false; gyro["active"] = true; }
        if (c.Id is "gyro-before-bad" or "structure-before-bad")
        { items.RemoveAt(3); items.Insert(0, gyro); }
        if (c.Id == "two-bad-reverse")
        { var gun2 = items[1]!; items.RemoveAt(1); items.Insert(0, gun2); }
        return request;
    }

    internal static StaticDataFixture Files(HostCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        if (c.Id.StartsWith("same-state", StringComparison.Ordinal))
            Change(484, row =>
            {
                var effects = row["dogmaEffects"]!.AsArray();
                var overload = effects.Single(e => e!["effectID"]!.GetValue<int>() == 3025);
                effects.Remove(overload);
            });
        if (c.Id.StartsWith("two-bad", StringComparison.Ordinal))
            Change(178, row => row["dogmaAttributes"]!.AsArray().Single(a =>
                a!["attributeID"]!.GetValue<int>() == 128)!["value"] = 2);
        // The independent structural controls retain the exact original 31 files and manifest.
        // EffectFixture seals provenance for admitted controls; do that before recording identity.
        if (!c.Independent) files.Seal();
        return files;

        void Change(int id, Action<JsonObject> edit)
        {
            var count = 0;
            foreach (var path in files.Content.Keys.ToArray())
            {
                if (Path.GetFileNameWithoutExtension(path) != "typeDogma") continue;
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
            Assert.True(count > 0);
        }
    }
}
