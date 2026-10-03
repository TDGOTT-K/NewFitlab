using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

public sealed class ApplicationFixture : IDisposable
{
    private readonly string directory = Path.Combine(StaticDataFixture.Root, "artifacts", "T126",
        Guid.NewGuid().ToString("N"));
    internal InstanceFixture Original { get; } = new();
    internal SdeStore Store { get; }
    public ApplicationFixture() => Store = Original.Store(directory);
    internal JsonObject Request(bool caracal = false) => JsonNode.Parse(Original.Request(caracal
        ? "caracal-heavy-example-skills" : "rifter-example-skills"))!.AsObject();
    internal EveFitInstancePlan Plan(JsonObject request, AdmittedEveStaticData? data = null)
        => Original.Plan(InstanceFixture.Bytes(request), data);
    internal static EveOrdinaryEffectApplicationResult Apply(EveFitInstancePlan plan,
        AdmittedEveStaticData? data = null) => EveOrdinaryEffectApplication.Compile(plan, data ?? plan.Data);
    internal static EveOrdinaryEffectApplicationPlan Success(EveOrdinaryEffectApplicationResult result)
    {
        Assert.Null(result.Error); Assert.True(result.Succeeded);
        return Assert.IsType<EveOrdinaryEffectApplicationPlan>(result.Plan);
    }

    internal static void Row(StaticDataFixture files, string table, int id, Action<JsonObject> change,
        bool remove = false)
    {
        foreach (var path in files.Content.Keys.Where(p => p.EndsWith("/" + table + ".jsonl",
            StringComparison.Ordinal)).ToArray())
        {
            var rows = StaticDataFixture.Lines(files.Content[path])
                .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
            foreach (var row in rows.Where(r => r["_key"]!.GetValue<int>() == id).ToArray())
            {
                if (remove) rows.Remove(row);
                else change(row);
            }
            files.Content[path] = System.Text.Encoding.UTF8.GetBytes(
                string.Join("\n", rows.Select(r => r.ToJsonString())) + "\n");
        }
    }
    internal static void References(StaticDataFixture files, int type, Action<JsonArray> change)
        => Row(files, "typeDogma", type, row => change(row["dogmaEffects"]!.AsArray()));
    internal static JsonObject Modifier(JsonObject row, int ordinal = 0)
        => row["modifierInfo"]!.AsArray()[ordinal]!.AsObject();
    internal static void Modules(JsonObject request, string field, bool value)
    {
        foreach (var item in request["items"]!.AsArray()) item![field] = value;
    }
    public void Dispose() => Directory.Delete(directory, true);
}
