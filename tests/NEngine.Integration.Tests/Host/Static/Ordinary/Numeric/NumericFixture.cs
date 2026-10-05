using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Input;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;

internal static class NumericFixture
{
    // Only synthetic Host fault/graph controls use this metadata completion; original values remain intact.
    internal static StaticDataFixture Complete(StaticDataFixture files)
    {
        var attributes = ApplicationFixture.Rows(files, "dogmaAttributes");
        foreach (var (id, unit, value) in new (int, int?, double)[]
            { (14, null, 8), (48, 106, 1000), (11, 107, 1000), (1132, 120, 400),
                (49, 106, 0), (15, 107, 0), (50, 106, 0), (30, 107, 0),
                (101, null, 0), (102, null, 0), (1544, null, 0), (978, null, 0), (763, null, 0) })
        {
            var row = attributes.SingleOrDefault(r => r["_key"]!.GetValue<int>() == id);
            if (row is null) { row = InstanceFixture.Attribute(id); attributes.Add(row); }
            if (unit.HasValue) row["unitID"] = unit.Value;
            if (row["defaultValue"] is null) row["defaultValue"] = value;
        }
        foreach (var (id, unit) in new (int, int?)[] { (352, null), (283, 9), (1271, 128) })
        {
            if (attributes.Any(r => r["_key"]!.GetValue<int>() == id)) continue;
            var row = InstanceFixture.Attribute(id, unit); row["defaultValue"] = 0.0;
            attributes.Add(row);
        }
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        foreach (var id in new[] { 106, 107, 120 })
            if (units.All(r => r["_key"]!.GetValue<int>() != id))
                units.Add(new JsonObject { ["_key"] = id, ["name"] = "Qualification unit " + id });
        foreach (var (id, name) in new[] { (9, "m3"), (128, "Mbit/s") })
            if (units.All(r => r["_key"]!.GetValue<int>() != id))
                units.Add(new JsonObject { ["_key"] = id, ["name"] = name });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        return files;
    }
}
