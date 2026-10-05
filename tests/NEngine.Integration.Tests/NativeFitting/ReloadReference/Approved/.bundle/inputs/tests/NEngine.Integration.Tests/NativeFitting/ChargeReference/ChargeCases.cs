using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeReference;

internal sealed record ChargeCase(string Id, bool Caracal = false, bool Cross = false,
    bool Offline = false, bool WrongSize = false, string? GroupControl = null, bool CpuFault = false);

internal static class ChargeCases
{
    internal static readonly ChargeCase Alternate = new("explicit-second-group", GroupControl: "second");
    internal static readonly ChargeCase[] All =
    [
        new("rifter-original"), new("caracal-original", Caracal: true),
        new("rifter-cross", Cross: true), new("caracal-cross", Caracal: true, Cross: true),
        new("offline-cross", Cross: true, Offline: true), new("size-mismatch", WrongSize: true),
        new("explicit-last-group", GroupControl: "last"), new("group-unit", GroupControl: "unit"),
        new("group-negative", GroupControl: "negative"), new("group-missing", GroupControl: "missing"),
        new("pair-before-cpu", Cross: true, CpuFault: true), new("cpu-alone", CpuFault: true),
    ];

    internal static byte[] OriginalBytes(ChargeCase c) => File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/Dogma/Fixtures",
        (c.Caracal ? "caracal-heavy-example-skills" : "rifter-example-skills") + ".request.json"));
    internal static JsonObject Original(ChargeCase c) => JsonNode.Parse(OriginalBytes(c))!.AsObject();
    internal static JsonObject Request(ChargeCase c)
    {
        var request = Original(c);
        if (c.Cross) request["items"]![0]!["chargeTypeId"] = c.Caracal ? 178 : 209;
        if (c.Offline) request["items"]![0]!["online"] = false;
        return request;
    }

    internal static StaticDataFixture Files(ChargeCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        if (c.WrongSize) Change("typeDogma", 178, row => Value(row, 128, 2));
        if (c.CpuFault) Change("dogmaAttributes", 49, row => row["unitID"] = 107);
        if (c.GroupControl == "unit") Change("dogmaAttributes", 604, row => row["unitID"] = 117);
        if (c.GroupControl == "negative") Change("typeDogma", 484, row => Value(row, 604, -1));
        if (c.GroupControl is "last" or "second" or "missing") Change("typeDogma", 484, row =>
        {
            var attrs = row["dogmaAttributes"]!.AsArray();
            var first = attrs.Single(a => a!["attributeID"]!.GetValue<int>() == 604)!;
            if (c.GroupControl is "last" or "second")
                first["attributeID"] = c.GroupControl == "last" ? 610 : 605;
            else foreach (var entry in attrs.Where(a =>
                new[] { 604, 605, 606, 609, 610 }.Contains(a!["attributeID"]!.GetValue<int>())).ToArray())
                attrs.Remove(entry);
        });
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
            Assert.True(count > 0, table + "/" + id);
        }
    }

    private static void Value(JsonObject row, int attribute, double value)
        => row["dogmaAttributes"]!.AsArray().Single(a =>
            a!["attributeID"]!.GetValue<int>() == attribute)!["value"] = value;
}
