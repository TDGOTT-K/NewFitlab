using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;

internal static class EmptyDroneFixture
{
    internal static StaticDataFixture Files(string name, JsonArray changes, MixedTailCase? mixed = null)
    {
        var files = MixedTailCases.Files(mixed ?? new("gun-missile"), changes);
        switch (name)
        {
            case "count-negative": Default(-1); break;
            case "count-fraction": Default(0.5); break;
            case "count-unit": Definition(352, "unitID", JsonValue.Create(9)); break;
            case "bay-negative": Value(283, -1); break;
            case "bay-unit": Definition(283, "unitID", JsonValue.Create(128)); break;
            case "bandwidth-negative": Value(1271, -1); break;
            case "bandwidth-unit": Definition(1271, "unitID", JsonValue.Create(9)); break;
            case "bay-negative-bandwidth-unit":
                Value(283, -1); Definition(1271, "unitID", JsonValue.Create(9)); break;
            case "count-negative-bay-unit": Default(-1); Definition(283, "unitID", JsonValue.Create(128)); break;
            case "nonzero": Default(5); Value(283, 12.5); Value(1271, 7.25); break;
            case "negative-zero": Default(-0.0); Value(283, -0.0); Value(1271, -0.0); break;
            case "int-max": Default(int.MaxValue); break;
            case "int-max-plus-one": Default((double)int.MaxValue + 1); break;
            case "large-integer": Default(9007199254740992d); break;
            case "max-fraction": Default(int.MaxValue + 0.5); break;
            case "nonfinite": Definition(352, "defaultValue", JsonNode.Parse("1e400")); break;
            case "count-missing": Definition(352, "defaultValue", null); break;
            case "suffix-with-context": Default(-1); Value(48, 0); Value(14, 1); break;
        }
        if (changes.Count > 0) Seal(files, changes);
        return files;

        void Default(double value) => Definition(352, "defaultValue", JsonValue.Create(value));
        void Definition(int id, string field, JsonNode? value)
            => Edit(files, changes, "dogmaAttributes", id, r => r, field, value);
        void Value(int attribute, double value)
            => Edit(files, changes, "typeDogma", 587, r => r["dogmaAttributes"]!.AsArray()
                .Single(a => a!["attributeID"]!.GetValue<int>() == attribute)!.AsObject(),
                "value", JsonValue.Create(value));
    }

    private static void Edit(StaticDataFixture files, JsonArray changes, string table, int id,
        Func<JsonObject, JsonObject> target, string field, JsonNode? value)
    {
        var count = 0;
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (Path.GetFileNameWithoutExtension(path) != table) continue;
            var lines = StaticDataFixture.Lines(files.Content[path]);
            var changed = false;
            for (var i = 0; i < lines.Count; i++)
            {
                var row = JsonNode.Parse(lines[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != id) continue;
                var original = row.DeepClone().AsObject();
                var before = target(row)[field]?.DeepClone();
                if (value is null) target(row).Remove(field);
                else target(row)[field] = value.DeepClone();
                var restored = row.DeepClone().AsObject();
                if (before is null) target(restored).Remove(field);
                else target(restored)[field] = before;
                HullJson.Equal(original, restored, "control/" + table + "/" + id);
                changes.Add(new JsonObject { ["File"] = path, ["Line"] = i + 1, ["Field"] = field,
                    ["OriginalRawLine"] = lines[i], ["AlteredRawLine"] = row.ToJsonString(),
                    ["OriginalRecord"] = original, ["AlteredRecord"] = row.DeepClone() });
                lines[i] = row.ToJsonString(); count++; changed = true;
            }
            if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines) + "\n");
        }
        Assert.Equal(1, count);
    }

    private static void Seal(StaticDataFixture files, JsonArray changes)
    {
        var paths = changes.Select(c => c!["File"]!.GetValue<string>())
            .Where(p => p.EndsWith(".jsonl", StringComparison.Ordinal)).Distinct().ToArray();
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (!path.EndsWith("provenance.json", StringComparison.Ordinal)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = paths.Where(p => p.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (affected.Length == 0) continue;
            var original = JsonNode.Parse(files.Content[path])!.AsObject();
            var row = original.DeepClone().AsObject();
            foreach (var file in affected)
            {
                var hash = StaticDataFixture.Hash(files.Content[file]);
                if (row["tables"] is JsonObject tables)
                {
                    var table = tables[Path.GetFileNameWithoutExtension(file)]!;
                    table["sha256"] = hash; table["records"] = StaticDataFixture.Lines(files.Content[file]).Count;
                }
                else row["sha256"] = hash;
            }
            changes.Add(new JsonObject { ["File"] = path, ["OriginalRecord"] = original,
                ["AlteredRecord"] = row.DeepClone(), ["Kind"] = "sibling-provenance-hashes" });
            files.Content[path] = Encoding.UTF8.GetBytes(row.ToJsonString());
        }
        files.Seal(provenance: false);
    }

    internal static EveOrdinaryQualificationPlan Plan(EveFitInstancePlan instances, bool suffix = true)
    {
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(instances, instances.Data);
        Assert.True(app.Succeeded, app.Error?.ToString());
        var planning = suffix
            ? EveOrdinaryQualificationPlanning.CreateWithGroupsWeaponTailsAndEmptyDroneResources(app, charge)
            : EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(app, charge);
        Assert.Null(planning.Error);
        var plan = Assert.IsType<EveOrdinaryQualificationPlan>(planning.Plan);
        Assert.Same(instances, plan.InstancePlan); Assert.Same(app, plan.Application);
        Assert.Same(charge, plan.WeaponPlan!.ChargeValidation);
        return plan;
    }

    internal static AdmittedEveNativeQuery Query(EveOrdinaryQualificationPlan plan,
        StaticAttributeQuery[]? users = null, IReadOnlyList<EveDeclarativeEffectPlan>? expansions = null)
    {
        var result = EveNativeGraphAdmission.CompileExpandedQualified(plan.InstancePlan, plan.InstancePlan.Data,
            expansions ?? plan.Application.Plan!.Expansions, users ?? [new("ship", 283), new("pilot", 352, true)],
            plan.RootPlan);
        Assert.Null(result.Error); return Assert.IsType<AdmittedEveNativeQuery>(result.Query);
    }

    internal static void Depth(StaticDataFixture files, int depth, bool userRoot = false, bool cycle = false)
    {
        var path = files.Content.Keys.Single(p => Path.GetFileNameWithoutExtension(p) == "dogmaAttributes"
            && StaticDataFixture.Lines(files.Content[p]).Any(l => JsonNode.Parse(l)!["_key"]!.GetValue<int>() == 352));
        var rows = StaticDataFixture.Lines(files.Content[path]).Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        rows.Single(r => r["_key"]!.GetValue<int>() == 352)["minAttributeID"] = 990100;
        for (var i = 0; i < depth - 1; i++)
        {
            var row = new JsonObject { ["_key"] = 990100 + i, ["name"] = "drone-depth-" + i,
                ["stackable"] = true, ["defaultValue"] = 0 };
            if (i < depth - 2) row["minAttributeID"] = 990101 + i;
            else if (cycle) row["minAttributeID"] = 352;
            rows.Add(row);
        }
        if (userRoot) rows.Add(new JsonObject { ["_key"] = 990999, ["name"] = "drone-user-depth",
            ["stackable"] = true, ["defaultValue"] = 0, ["minAttributeID"] = 352 });
        files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', rows.Select(r => r.ToJsonString())) + "\n");
        var changes = new JsonArray(new JsonObject { ["File"] = path }); Seal(files, changes);
    }

    internal static void UnitZero(StaticDataFixture files)
    {
        var changes = new JsonArray();
        Edit(files, changes, "dogmaAttributes", 352, r => r, "unitID", JsonValue.Create(0));
        var units = StaticDataFixture.MainPath("dogmaUnits");
        var rows = StaticDataFixture.Lines(files.Content[units]).Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        if (rows.All(r => r["_key"]!.GetValue<int>() != 0))
        {
            rows.Add(new JsonObject { ["_key"] = 0, ["name"] = "zero-unit-control" });
            files.Content[units] = Encoding.UTF8.GetBytes(string.Join('\n', rows.Select(r => r.ToJsonString())) + "\n");
            changes.Add(new JsonObject { ["File"] = units });
        }
        Seal(files, changes);
    }
}
