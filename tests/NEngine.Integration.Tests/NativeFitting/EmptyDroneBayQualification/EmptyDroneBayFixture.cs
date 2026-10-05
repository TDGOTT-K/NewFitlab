using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;

internal static class EmptyDroneBayFixture
{
    internal const string RangeMessage = "Finite bounded native drone control distance required.";
    internal const string OverflowMessage = "Arithmetic operation resulted in an overflow.";
    internal static readonly EveNativeQualificationRoot[] Suffix =
        [new("pilot", 352), new("ship", 283), new("ship", 1271),
            new("pilot", 458), new("ship", 283), new("ship", 1271)];

    internal static byte[] Input(MixedTailCase? mixed = null, bool empty = false)
    {
        var input = MixedTailCases.Input(mixed ?? new("gun-missile"));
        if (!empty)
        {
            var identity = input;
            if (mixed?.MissileFirst == true)
            {
                var canonical = JsonNode.Parse(input)!.AsObject();
                var items = canonical["items"]!.AsArray(); Assert.Equal(2, items.Count);
                canonical["items"] = new JsonArray(items[1]!.DeepClone(), items[0]!.DeepClone());
                canonical["items"]![0]!["slotIndex"] = 0;
                canonical["items"]![1]!["slotIndex"] = 1;
                identity = Encoding.UTF8.GetBytes(canonical.ToJsonString());
            }
            Assert.Equal("40f332eacb199af6147dc16332aadb93b8626d4a3ee762ba9f96158b01c64bad",
                StaticDataFixture.Hash(identity));
            return input;
        }
        var request = JsonNode.Parse(input)!.AsObject(); request["items"] = new JsonArray();
        return Encoding.UTF8.GetBytes(request.ToJsonString());
    }

    internal static StaticDataFixture Files(string name = "natural", MixedTailCase? mixed = null)
    {
        var changes = new JsonArray();
        var files = mixed is null ? new StaticDataFixture() : MixedTailCases.Files(mixed, changes);
        switch (name)
        {
            case "range-upper": Value(1373, 458, JsonValue.Create(1e9)); break;
            case "range-over": Value(1373, 458, JsonValue.Create(double.BitIncrement(1e9))); break;
            case "count-intmax": Default(352, JsonValue.Create(2147483647d)); break;
            case "count-intmax-plus-one": Default(352, JsonValue.Create(2147483648d)); break;
            case "final-zero": Bound(JsonNode.Parse("0.0")); break;
            case "final-minus-zero": Bound(JsonNode.Parse("-0.0")); break;
            case "final-negative": Bound(JsonNode.Parse("-1.0")); break;
            case "count-over-final-negative":
                Bound(JsonNode.Parse("-1.0")); Default(352, JsonValue.Create(2147483648d)); break;
            case "nonzero": Default(352, JsonValue.Create(5d));
                Value(587, 283, JsonValue.Create(12.5)); Value(587, 1271, JsonValue.Create(7.25)); break;
            case "negative-zero": Default(352, JsonNode.Parse("-0.0"));
                Value(587, 283, JsonNode.Parse("-0.0")); Value(587, 1271, JsonNode.Parse("-0.0"));
                Bound(JsonNode.Parse("-0.0")); break;
            case "context-negative": Bound(JsonNode.Parse("-1.0"));
                Value(587, 48, JsonValue.Create(0)); Value(587, 14, JsonValue.Create(1)); break;
            case "early-negative": Value(1373, 458, JsonNode.Parse("-1.0")); break;
            case "early-minus-zero": Value(1373, 458, JsonNode.Parse("-0.0")); break;
            case "early-unit": Edit(files, "dogmaAttributes", 458, r => r, "unitID", JsonValue.Create(9)); break;
            case "count-negative": Default(352, JsonValue.Create(-1)); break;
            case "bay-unit": Edit(files, "dogmaAttributes", 283, r => r, "unitID", JsonValue.Create(128)); break;
            case "bandwidth-negative": Value(587, 1271, JsonValue.Create(-1)); break;
        }
        Seal(files); return files;

        void Default(int id, JsonNode? value) => Edit(files, "dogmaAttributes", id, r => r, "defaultValue", value);
        void Value(int type, int attribute, JsonNode? value) => Edit(files, "typeDogma", type,
            r => r["dogmaAttributes"]!.AsArray().Single(a =>
                a!["attributeID"]!.GetValue<int>() == attribute)!.AsObject(), "value", value);
        void Bound(JsonNode? value)
        {
            Edit(files, "dogmaAttributes", 458, r => r, "maxAttributeID", JsonValue.Create(459));
            Default(459, value);
        }
    }

    internal static void Edit(StaticDataFixture files, string table, int id,
        Func<JsonObject, JsonObject> target, string field, JsonNode? value)
    {
        var occurrences = 0;
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (Path.GetFileNameWithoutExtension(path) != table) continue;
            var rows = StaticDataFixture.Lines(files.Content[path]); var changed = false;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = JsonNode.Parse(rows[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != id) continue;
                var before = row.DeepClone().AsObject(); var old = target(row)[field]?.DeepClone();
                if (value is null) target(row).Remove(field); else target(row)[field] = value.DeepClone();
                var restored = row.DeepClone().AsObject();
                if (old is null) target(restored).Remove(field); else target(restored)[field] = old;
                HullJson.Equal(before, restored, "independent-control/" + table + "/" + id);
                rows[i] = row.ToJsonString(); changed = true; occurrences++;
            }
            if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', rows) + "\n");
        }
        Assert.Equal(1, occurrences);
    }

    internal static void Seal(StaticDataFixture files)
    {
        // Keep original provenance fields; update only hashes/counts of real sibling tables.
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (!path.EndsWith("provenance.json", StringComparison.Ordinal)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var siblings = files.Content.Keys.Where(p => p.StartsWith(prefix, StringComparison.Ordinal)
                && p.EndsWith(".jsonl", StringComparison.Ordinal)).ToArray();
            var row = JsonNode.Parse(files.Content[path])!.AsObject();
            foreach (var sibling in siblings)
            {
                if (row["tables"] is JsonObject tables)
                {
                    var table = tables[Path.GetFileNameWithoutExtension(sibling)]!;
                    table["sha256"] = StaticDataFixture.Hash(files.Content[sibling]);
                    table["records"] = StaticDataFixture.Lines(files.Content[sibling]).Count;
                }
                else row["sha256"] = StaticDataFixture.Hash(files.Content[sibling]);
            }
            files.Content[path] = Encoding.UTF8.GetBytes(row.ToJsonString());
        }
        files.Seal(provenance: false);
    }

    internal static EveFitInstancePlan Instances(StaticDataFixture files, byte[]? input = null)
    {
        var bytes = input ?? Input(); var admitted = EveFitInstanceAdmission.Compile(bytes, files.Admit());
        Assert.Null(admitted.Error); var plan = Assert.IsType<EveFitInstancePlan>(admitted.Plan);
        WeaponSourceAssertions.Verify(plan, files, bytes); return plan;
    }

    internal static EveOrdinaryQualificationPlan Plan(EveFitInstancePlan instances)
    {
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(instances, instances.Data);
        Assert.True(app.Succeeded, app.Error?.ToString());
        var planning = EveOrdinaryQualificationPlanning.CreateWithGroupsWeaponTailsAndEmptyDroneBay(app, charge);
        Assert.Null(planning.Error); var plan = Assert.IsType<EveOrdinaryQualificationPlan>(planning.Plan);
        Assert.Same(app, plan.Application); Assert.Same(instances, plan.InstancePlan);
        Assert.Same(charge, plan.WeaponPlan!.ChargeValidation); return plan;
    }

    internal static AdmittedEveNativeQuery Query(EveOrdinaryQualificationPlan plan,
        StaticAttributeQuery[]? users = null) => EmptyDroneFixture.Query(plan,
            users ?? [new("ship", 283), new("pilot", 458, true), new("pilot", 352, true)]);

    internal static void Close(EveNativeQualificationSession session, bool explain, bool release, int expected)
    {
        if (explain)
        {
            var result = session.CompleteUserExplanation(release);
            Assert.Equal(expected, result.Reads.Count); Assert.Same(result, session.CompleteUserExplanation(release));
        }
        else
        {
            var result = session.CompleteUserEvaluation(release);
            Assert.Equal(expected, result.CompletedRootIndices.Count);
            Assert.Same(result, session.CompleteUserEvaluation(release));
        }
        Assert.True(session.IsCompleted);
        Assert.Throws<InvalidOperationException>(() => session.ReadNextQualificationRoot());
    }

    internal static EveOrdinaryQualificationPlan ReplaceRangeRoot(EveOrdinaryQualificationPlan original,
        EveNativeQualificationRoot root)
    {
        var roots = original.RootPlan.Roots.ToArray(); roots[^3] = root;
        var admitted = EveNativeQualificationRootAdmission.AdmitWithReloadSpans(original.InstancePlan,
            roots, original.RootPlan.ReloadSpans);
        Assert.Null(admitted.Error);
        var ctor = typeof(EveOrdinaryQualificationPlan).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(c => c.GetParameters().Length == 10);
        // Synthetic plan/session boundary, not an observation of the old public fitting entrance.
        return (EveOrdinaryQualificationPlan)ctor.Invoke([original.Application, admitted.Plan!, original.RigSize,
            original.Slots.Count(s => s.Slot == EveInstallationSlot.Rig), original.GroupPlan, original.WeaponPlan,
            original.FlightPlan, original.TailPlan, true, true]);
    }
}
