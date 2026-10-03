using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

internal static class ApplicationFixture
{
    internal static StaticDataFixture Files(int effect = 9000, int category = 0,
        JsonObject[]? modifiers = null, bool isDefault = true)
    {
        var files = EffectFixture.Control(effect, modifiers ?? [EffectFixture.Modifier()], category);
        if (effect == 101)
            InstanceFixture.Rows(files, "dogmaEffects", Rows(files, "dogmaEffects").Last());
        foreach (var id in new[] { 12, 16 })
            if (Rows(files, "dogmaEffects").All(e => e["_key"]!.GetValue<int>() != id)) AddEffect(files, id);
        var attributes = Rows(files, "dogmaAttributes");
        foreach (var id in new[] { 50, 49, 30, 15 })
        {
            var attribute = InstanceFixture.Attribute(id);
            attribute["defaultValue"] = 0;
            attributes.Add(attribute);
        }
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        SetEffects(files, 20, (effect, isDefault));
        return files;
    }

    internal static JsonObject Request(bool online = true, bool active = false, bool hot = false)
    {
        var request = InstanceFixture.BasicRequest();
        var item = request["items"]![0]!;
        item["online"] = online; item["active"] = active; item["overheated"] = hot;
        return request;
    }

    internal static void SetEffects(StaticDataFixture files, int type, params (int Id, bool Default)[] effects)
    {
        var rows = Rows(files, "typeDogma");
        var row = rows.SingleOrDefault(r => r["_key"]!.GetValue<int>() == type);
        if (row is null) { row = InstanceFixture.Dogma(type); rows.Add(row); }
        row["dogmaEffects"] = new JsonArray(effects.Select(e => (JsonNode?)new JsonObject
            { ["effectID"] = e.Id, ["isDefault"] = e.Default }).ToArray());
        var group = Rows(files, "types").Single(t => t["_key"]!.GetValue<int>() == type)["groupID"]!.GetValue<int>();
        if (Rows(files, "groups").Single(g => g["_key"]!.GetValue<int>() == group)["categoryID"]!.GetValue<int>() == 7
            && !effects.Any(e => e.Id is 12 or 13 or 11 or 2663))
            row["dogmaEffects"]!.AsArray().Add(new JsonObject { ["effectID"] = 12, ["isDefault"] = false });
        InstanceFixture.Rows(files, "typeDogma", rows.ToArray());
    }

    internal static IEnumerable<EveOrdinaryEffectCoverage> OrdinaryCoverage(EveOrdinaryEffectResult result)
    {
        Assert.All(result.Coverage.Where(c => c.EffectId == 12), c =>
        {
            Assert.Equal(EveOrdinaryEffectState.InstallationMarker, c.State);
            Assert.False(c.IsDefault); Assert.Null(c.Error); Assert.Null(c.TargetCount);
        });
        return result.Coverage.Where(c => c.EffectId != 12);
    }

    internal static IEnumerable<EveDeclarativeEffectPlan> Declarations(EveOrdinaryEffectPlan plan)
    {
        var selected = plan.Coverage.Where(c => c.State is EveOrdinaryEffectState.AppliedStatic
            or EveOrdinaryEffectState.ResolvedNoTargets).Select(c => (c.SourceId, c.EffectId)).ToArray();
        var declarations = plan.Expansions.Where(e => e.EffectId != 16).ToArray();
        Assert.Equal(selected, declarations.Select(e => (e.SourceId, e.EffectId)));
        var resources = plan.Expansions.Where(e => e.EffectId == 16).ToArray();
        Assert.Equal(plan.InstancePlan.Instances.Where(i => i.Id.StartsWith("module.", StringComparison.Ordinal)
            && i.Online).Select(i => i.Id), resources.Select(e => e.SourceId));
        Assert.Equal(resources, plan.Expansions.TakeLast(resources.Length));
        foreach (var resource in resources)
        {
            Assert.Equal(new[] { resource.SourceId + ".cpu-load", resource.SourceId + ".power-load" },
                resource.Edges.Select(e => e.Id));
            Assert.Equal(new[] { 50, 30 }, resource.Edges.Select(e => e.SourceAttribute));
            Assert.Equal(new[] { 49, 15 }, resource.Edges.Select(e => e.TargetAttribute));
            Assert.All(resource.Edges, e =>
            {
                Assert.Equal(resource.SourceId, e.SourceId); Assert.Equal("ship", e.TargetId);
                Assert.Equal(2, e.Operation); Assert.False(e.PenaltyEligible);
                Assert.Equal(16, e.EffectId); Assert.Equal("default", e.PenaltyGroup); Assert.Null(e.Formula);
            });
        }
        return declarations;
    }

    internal static List<JsonObject> Rows(StaticDataFixture files, string table)
        => StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath(table)])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();

    internal static void AddEffect(StaticDataFixture files, int id, int category = 0,
        params JsonObject[] modifiers)
    {
        var rows = Rows(files, "dogmaEffects");
        rows.Add(EffectFixture.Effect(id, modifiers, category));
        InstanceFixture.Rows(files, "dogmaEffects", rows.ToArray());
    }

    internal static void Group(StaticDataFixture files, int type, int group, int category)
    {
        var types = Rows(files, "types");
        types.Single(t => t["_key"]!.GetValue<int>() == type)["groupID"] = group;
        InstanceFixture.Rows(files, "types", types.ToArray());
        var groups = Rows(files, "groups");
        if (groups.All(g => g["_key"]!.GetValue<int>() != group))
            groups.Add(new JsonObject { ["_key"] = group, ["categoryID"] = category,
                ["name"] = new JsonObject { ["en"] = "Control" }, ["published"] = true });
        InstanceFixture.Rows(files, "groups", groups.ToArray());
    }
}
