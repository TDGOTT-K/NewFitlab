using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;

namespace NEngine.Integration.Tests.NativeFitting.GroupReference;

internal sealed record GroupCase(string Id, bool Caracal = false, bool Rigs = false,
    double? Quantity = null, double? Online = null, double? ActiveLimit = null,
    int ActiveCount = 0, bool OfflineLast = false, double? Hardpoints = null,
    bool MultipleGroups = false, bool Reverse = false, bool BothMarkers = false, bool InvalidActive = false);

internal static class GroupCases
{
    internal static readonly GroupCase[] All =
    [
        new("rifter-original"), new("caracal-original", Caracal: true), new("three-rig", Rigs: true),
        new("turret-over-offline", OfflineLast: true, Hardpoints: 2),
        new("launcher-over-reversed", Caracal: true, Hardpoints: 4, Reverse: true),
        new("group-exact", Quantity: 3, Online: 3, ActiveLimit: 2, ActiveCount: 2),
        new("group-exceeded", Quantity: 2, Online: 2, ActiveLimit: 1, ActiveCount: 2),
        new("offline-excluded", Quantity: 3, Online: 2, ActiveLimit: 2, ActiveCount: 2, OfflineLast: true),
        new("inactive-excluded", Quantity: 3, Online: 3, ActiveLimit: 1, ActiveCount: 1),
        new("zero-unlimited", Quantity: 0, Online: 0, ActiveLimit: 0, ActiveCount: 3),
        new("multiple-groups", Quantity: 2, Online: 1, ActiveLimit: 1, ActiveCount: 2, MultipleGroups: true),
        new("multiple-groups-reversed", Quantity: 2, Online: 1, ActiveLimit: 1, ActiveCount: 2,
            MultipleGroups: true, Reverse: true),
        new("multiple-diagnostics", Quantity: 2, Online: 2, ActiveLimit: 1, ActiveCount: 2,
            Hardpoints: 2, BothMarkers: true),
        new("gyro-active-rejection", InvalidActive: true),
        new("launcher-group-exact", Caracal: true, Quantity: 5, Online: 5, ActiveLimit: 5, ActiveCount: 5),
        new("launcher-group-exceeded", Caracal: true, Quantity: 4, Online: 4, ActiveLimit: 4, ActiveCount: 5),
    ];

    internal static JsonObject Original(GroupCase c) => JsonNode.Parse(new InstanceFixture().Request(c.Caracal
        ? "caracal-heavy-example-skills" : "rifter-example-skills"))!.AsObject();

    internal static JsonObject Request(GroupCase c)
    {
        if (c.Rigs) return CalibrationCases.Request(new("three-rig", Rigs: [31680, 34268, 34268]));
        var request = Original(c);
        var items = request["items"]!.AsArray();
        var count = c.Caracal ? 5 : 3;
        for (var i = 0; i < c.ActiveCount; i++) items[i]!["active"] = true;
        if (c.OfflineLast) items[count - 1]!["online"] = false;
        if (!c.Id.EndsWith("original", StringComparison.Ordinal))
        {
            // Deliberately non-lexical input names distinguish input order from fitted-name display order.
            items[0]!["id"] = "weaponZ"; items[1]!["id"] = "weaponA"; items[2]!["id"] = "weaponM";
        }
        if (c.MultipleGroups)
        {
            var gyro = items[3]!.DeepClone(); gyro["id"] = "gyroZ"; gyro["slotIndex"] = 1; items.Add(gyro);
        }
        if (c.BothMarkers) items[2]!["slotIndex"] = 31;
        if (c.InvalidActive) items[3]!["active"] = true;
        if (c.Reverse)
        {
            var reversed = items.Reverse().Select(i => i!.DeepClone()).ToArray();
            items.Clear(); foreach (var item in reversed) items.Add(item);
        }
        return request;
    }

    internal static StaticDataFixture Files(GroupCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        var weapon = c.Caracal ? 501 : 484;
        Value(weapon, 1544, c.Quantity); Value(weapon, 978, c.Online); Value(weapon, 763, c.ActiveLimit);
        Value(c.Caracal ? 621 : 587, c.Caracal ? 101 : 102, c.Hardpoints);
        if (c.MultipleGroups) { Value(520, 1544, 1); Value(520, 978, 1); }
        if (c.InvalidActive) Value(520, 763, 0.5);
        if (c.BothMarkers) Change(484, row => row["dogmaEffects"]!.AsArray().Add(
            new JsonObject { ["effectID"] = 40, ["isDefault"] = false }));
        return files;

        void Value(int type, int attribute, double? value)
        {
            if (value is null) return;
            Change(type, row =>
            {
                var attrs = row["dogmaAttributes"]!.AsArray();
                var entry = attrs.SingleOrDefault(a => a!["attributeID"]!.GetValue<int>() == attribute);
                if (entry is null) attrs.Add(new JsonObject { ["attributeID"] = attribute, ["value"] = value });
                else entry["value"] = value.Value;
            });
        }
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
            Xunit.Assert.True(count > 0, "typeDogma/" + id);
        }
    }
}
