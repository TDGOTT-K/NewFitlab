using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph;

internal static class NativeGraphFixture
{
    internal static StaticDataFixture Files(int operation = 2, double source = 2, bool hasSource = true,
        bool targetBase = true, int effect = 9000, JsonObject[]? modifiers = null)
    {
        var files = EffectFixture.Control(effect, modifiers ?? [EffectFixture.Modifier(
            function: "ItemModifier", operation: operation, from: 114, target: 37)]);
        SetAttributes(files, 20, hasSource ? [(114, source)] : []);
        SetAttributes(files, 10, targetBase ? [(37, 10), (114, -0.0)] : [(114, -0.0)]);
        return files;
    }
    internal static void SetAttributes(StaticDataFixture files, int type, params (int Id, double Value)[] values)
    {
        var rows = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("typeDogma")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToArray();
        var row = rows.Single(r => r["_key"]!.GetValue<int>() == type);
        var attributes = row["dogmaAttributes"]!.AsArray();
        foreach (var (id, value) in values)
        {
            var existing = attributes.FirstOrDefault(a => a!["attributeID"]!.GetValue<int>() == id);
            if (existing is null) attributes.Add(new JsonObject { ["attributeID"] = id, ["value"] = value });
            else existing["value"] = value;
        }
        InstanceFixture.Rows(files, "typeDogma", rows);
    }
    internal static void Definitions(StaticDataFixture files, Action<List<JsonObject>> change)
    {
        var rows = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("dogmaAttributes")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        change(rows); InstanceFixture.Rows(files, "dogmaAttributes", rows.ToArray());
    }
    internal static AdmittedEveNativeQuery Query(EffectFixture fixture,
        EveNativeEffectSelection[]? selections = null, StaticAttributeQuery[]? roots = null)
        => Query(fixture.Plan, selections ?? [], roots ?? [new("ship", 37)]);

    internal static AdmittedEveNativeQuery Query(EveFitInstancePlan plan,
        IReadOnlyList<EveNativeEffectSelection> selections, IReadOnlyList<StaticAttributeQuery> roots)
    {
        var result = EveNativeGraphAdmission.Compile(plan, plan.Data, selections, roots);
        Assert.Null(result.Error); return Assert.IsType<AdmittedEveNativeQuery>(result.Query);
    }
    internal static void Compare(EffectFixture fixture, AdmittedEveNativeQuery query)
    {
        var expected = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, query.Selections);
        NativeGraphOracle.Compare(query, expected.Graph, expected.Bindings);
    }
}
