using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.OrdinaryQualification;

internal static class QualificationFixture
{
    internal static EveOrdinaryQualificationPlan Plan(EffectFixture fixture)
    {
        var application = EveOrdinaryEffectApplication.CompileWithInstallation(fixture.Plan, fixture.Data);
        Assert.Null(application.Error);
        var result = EveOrdinaryQualificationPlanning.Create(application);
        Assert.Null(result.Error);
        var plan = Assert.IsType<EveOrdinaryQualificationPlan>(result.Plan);
        Assert.Same(application, plan.Application);
        Assert.Same(application.InstallationValidation, plan.InstallationValidation);
        Assert.Same(application.InstallationValidation!.Slots, plan.Slots);
        Assert.Same(fixture.Plan, plan.InstancePlan);
        Assert.Same(fixture.Plan, plan.RootPlan.InstancePlan);
        return plan;
    }

    internal static AdmittedEveNativeQuery Query(EveOrdinaryQualificationPlan plan,
        StaticAttributeQuery[]? users = null, AdmittedEveNativeQualificationRootPlan? roots = null,
        IReadOnlyList<EveDeclarativeEffectPlan>? expansions = null)
    {
        var result = EveNativeGraphAdmission.CompileExpandedQualified(plan.InstancePlan, plan.InstancePlan.Data,
            expansions ?? plan.Application.Plan!.Expansions,
            users ?? [new("ship", 49), new("ship", 48)], roots ?? plan.RootPlan);
        Assert.Null(result.Error);
        return Assert.IsType<AdmittedEveNativeQuery>(result.Query);
    }

    internal static JsonObject Expected(string id)
        => JsonNode.Parse(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
            "tests/NEngine.Integration.Tests/NativeFitting/QualificationReference/expected.json")))![id]!.AsObject();

    internal static JsonNode? Serialize(object? value)
        => JsonSerializer.SerializeToNode(value, CalibrationCapture.Options);

    internal static void Equal(JsonNode? expected, JsonNode? actual)
        => Assert.True(JsonNode.DeepEquals(expected, actual),
            "Expected: " + expected?.ToJsonString() + "\nActual: " + actual?.ToJsonString());

    internal static void Change(StaticDataFixture files, string table, int id, Action<JsonObject> edit)
    {
        var count = 0;
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (Path.GetFileNameWithoutExtension(path) != table) continue;
            var rows = StaticDataFixture.Lines(files.Content[path]);
            var changed = false;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = JsonNode.Parse(rows[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != id) continue;
                edit(row); rows[i] = row.ToJsonString(); changed = true; count++;
            }
            if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', rows) + "\n");
        }
        Assert.True(count > 0);
    }

    internal static void Value(StaticDataFixture files, int type, int attribute, double value)
        => Change(files, "typeDogma", type, row =>
        {
            var values = row["dogmaAttributes"]!.AsArray();
            var entry = values.SingleOrDefault(a => a!["attributeID"]!.GetValue<int>() == attribute);
            if (entry is null) values.Add(new JsonObject { ["attributeID"] = attribute, ["value"] = value });
            else entry["value"] = value;
        });
}
