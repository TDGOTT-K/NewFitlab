using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;

namespace NEngine.Integration.Tests.NativeFitting.QualificationReference;

internal sealed record CalibrationCase(string Id, string? Input = null, int[]? Rigs = null,
    bool Offline = false, bool Reverse = false, double? CostSmall = null, double? CostMedium = null,
    double? Capacity = null, int? CostUnit = null, int? CapacityUnit = null,
    double? Cpu = null, double? Pg = null, int? CpuUnit = null, int? PgUnit = null);

internal static class CalibrationCases
{
    internal static readonly CalibrationCase[] All =
    [
        new("rifter-original"), new("caracal-original", "caracal-heavy-example-skills"),
        new("rifter-small", Rigs: [31680]), new("rifter-medium", Rigs: [34268]),
        new("caracal-small", "caracal-heavy-example-skills", [31680]),
        new("caracal-medium", "caracal-heavy-example-skills", [34268]),
        new("rig-offline", Rigs: [31680], Offline: true),
        new("rifter-conflict", "ordinary:rifter-conflict"),
        new("rifter-offline-conflict", "ordinary:rifter-offline-conflict"),
        new("rifter-slot31", "ordinary:rifter-slot31"),
        new("cpu-only", "ordinary:rifter-cpu-only-candidate"),
        new("pg-only", "ordinary:rifter-pg-only-candidate"),
        new("cpu-negative", Cpu: -100), new("pg-negative", Pg: -100),
        new("cpu-unit", CpuUnit: 107), new("pg-unit", PgUnit: 106),
        new("cpu-negative-pg-unit", Cpu: -100, PgUnit: 106),
        new("cpu-exceeded-pg-unit", Cpu: 200, PgUnit: 106),
        new("two-rig-exact", Rigs: [31680, 31680]),
        new("two-rig-exceeded", Rigs: [31680, 31680], Capacity: 399),
        new("two-rig-offline", Rigs: [31680, 31680], Offline: true),
        new("calibration-negative", Rigs: [31680, 31680], CostSmall: -100),
        new("calibration-sum-nonfinite", Rigs: [31680, 31680], CostSmall: double.MaxValue),
        new("calibration-capacity-negative", Rigs: [31680, 31680], Capacity: -1),
        new("calibration-cost-unit", Rigs: [31680, 31680], CostUnit: 120),
        new("calibration-capacity-unit", Rigs: [31680, 31680], CapacityUnit: 106),
        new("cpu-negative-cost-unit", Rigs: [31680, 31680], Cpu: -100, CostUnit: 120),
        new("cpu-exceeded-capacity-unit", Rigs: [31680, 31680], Cpu: 200, CapacityUnit: 106),
        new("cpu-negative-capacity-unit", Rigs: [31680, 31680], Cpu: -100, CapacityUnit: 106),
        new("cpu-exceeded-cost-unit", Rigs: [31680, 31680], Cpu: 200, CostUnit: 120),
        new("both-calibration-units", Rigs: [31680, 31680], CostUnit: 120, CapacityUnit: 106),
        new("cpu-and-calibration-negative", Rigs: [31680, 31680], Cpu: -100, CostSmall: -100),
        new("cpu-warning-calibration-negative", Rigs: [31680, 31680], Cpu: 200, CostSmall: -100),
        new("ordered-sum", Rigs: [31680, 34268, 34268], CostSmall: 9007199254740992, CostMedium: 1),
        new("reversed-sum", Rigs: [31680, 34268, 34268], Reverse: true,
            CostSmall: 9007199254740992, CostMedium: 1),
    ];

    internal static JsonObject Request(CalibrationCase c)
    {
        var bytes = c.Input?.StartsWith("ordinary:", StringComparison.Ordinal) == true
            ? File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
                "evidence/ordinary-qualification-preflight/round2", c.Input[9..] + ".input.json"))
            : new InstanceFixture().Request(c.Input ?? "rifter-example-skills");
        var request = JsonNode.Parse(bytes)!.AsObject();
        var items = request["items"]!.AsArray();
        var rigs = new List<JsonObject>();
        var names = new[] { "rigZ", "rigA", "rigM" };
        for (var i = 0; i < (c.Rigs?.Length ?? 0); i++)
            rigs.Add(new JsonObject { ["id"] = names[i], ["typeId"] = c.Rigs![i],
                ["slotIndex"] = i, ["online"] = !(c.Offline && i == 0) });
        if (c.Reverse) rigs.Reverse();
        foreach (var rig in rigs) items.Add(rig);
        return request;
    }

    internal static StaticDataFixture Files(CalibrationCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        Value(31680, 1153, c.CostSmall); Value(34268, 1153, c.CostMedium);
        Value(587, 1132, c.Capacity); Value(587, 49, c.Cpu); Value(587, 15, c.Pg);
        Unit(1153, c.CostUnit); Unit(1132, c.CapacityUnit);
        Unit(49, c.CpuUnit); Unit(15, c.PgUnit);
        return files;

        void Value(int type, int attribute, double? value)
        {
            if (value is null) return;
            Change("typeDogma", type, row =>
            {
                var entry = row["dogmaAttributes"]!.AsArray()
                    .Single(a => a!["attributeID"]!.GetValue<int>() == attribute)!;
                entry["value"] = value.Value;
            });
        }
        void Unit(int attribute, int? value)
        {
            if (value is not null) Change("dogmaAttributes", attribute, row => row["unitID"] = value.Value);
        }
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
            Xunit.Assert.True(count > 0, table + "/" + id);
        }
    }
}
