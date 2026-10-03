using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Input;

public sealed class InstanceInputRejectionTests(InstanceFixture fixture) : IClassFixture<InstanceFixture>
{
    [Theory]
    [InlineData("id", "\"_bad\"", EveFitInstanceFailure.Identity)]
    [InlineData("id", "\"中文\"", EveFitInstanceFailure.Identity)]
    [InlineData("id", "\"a\\n\"", EveFitInstanceFailure.Identity)]
    [InlineData("schemaVersion", "2", EveFitInstanceFailure.Identity)]
    [InlineData("buildNumber", "1", EveFitInstanceFailure.Identity)]
    [InlineData("omittedSkills", "\"trained\"", EveFitInstanceFailure.State)]
    [InlineData("name", "\" \"", EveFitInstanceFailure.Structure)]
    [InlineData("notes", "\"\\u0000\"", EveFitInstanceFailure.Structure)]
    [InlineData("folderId", "\" x\"", EveFitInstanceFailure.Structure)]
    [InlineData("folderId", "\"x\\tx\"", EveFitInstanceFailure.Structure)]
    [InlineData("shipTypeId", "999999", EveFitInstanceFailure.Reference)]
    [InlineData("shipTypeId", "484", EveFitInstanceFailure.Reference)]
    [InlineData("skills", "null", EveFitInstanceFailure.Structure)]
    [InlineData("items", "null", EveFitInstanceFailure.Structure)]
    [InlineData("tags", "null", EveFitInstanceFailure.Structure)]
    [InlineData("subsystems", "null", EveFitInstanceFailure.Structure)]
    [InlineData("drones", "null", EveFitInstanceFailure.Structure)]
    [InlineData("fighters", "null", EveFitInstanceFailure.Structure)]
    [InlineData("implants", "null", EveFitInstanceFailure.Structure)]
    [InlineData("boosters", "null", EveFitInstanceFailure.Structure)]
    [InlineData("tacticalModeTypeId", "1", EveFitInstanceFailure.Capability)]
    [InlineData("tacticalModeTypeId", "true", EveFitInstanceFailure.Structure)]
    [InlineData("inventory", "{}", EveFitInstanceFailure.Capability)]
    [InlineData("context", "{}", EveFitInstanceFailure.Capability)]
    [InlineData("metricContext", "{}", EveFitInstanceFailure.Capability)]
    [InlineData("futureFamily", "[]", EveFitInstanceFailure.Capability)]
    public void RootFailuresHaveActualFieldPath(string field, string value, EveFitInstanceFailure category)
    {
        var request = JsonNode.Parse(fixture.Request("rifter-example-skills"))!.AsObject();
        request[field] = JsonNode.Parse(value);
        Reject(request, category, "/" + field);
    }

    [Theory]
    [InlineData("drones")]
    [InlineData("fighters")]
    [InlineData("implants")]
    [InlineData("boosters")]
    [InlineData("subsystems")]
    public void NonemptySpecialFamiliesAreExplicitCapabilityLimits(string field)
    {
        var request = JsonNode.Parse(fixture.Request("rifter-example-skills"))!.AsObject();
        request[field] = new JsonArray(new JsonObject { ["id"] = "special", ["typeId"] = 1 });
        Reject(request, EveFitInstanceFailure.Capability, "/" + field);
        request[field] = new JsonArray((JsonNode?)null);
        Reject(request, EveFitInstanceFailure.Structure, "/" + field + "/0");
    }

    [Theory]
    [InlineData("id", "\"?\"", EveFitInstanceFailure.Identity)]
    [InlineData("typeId", "587", EveFitInstanceFailure.Reference)]
    [InlineData("typeId", "999999", EveFitInstanceFailure.Reference)]
    [InlineData("chargeTypeId", "484", EveFitInstanceFailure.Reference)]
    [InlineData("chargeTypeId", "999999", EveFitInstanceFailure.Reference)]
    [InlineData("slotIndex", "-1", EveFitInstanceFailure.State)]
    [InlineData("slotIndex", "32", EveFitInstanceFailure.State)]
    [InlineData("slotIndex", "0.5", EveFitInstanceFailure.Structure)]
    [InlineData("online", "null", EveFitInstanceFailure.Structure)]
    [InlineData("active", "1", EveFitInstanceFailure.Structure)]
    [InlineData("mutation", "{}", EveFitInstanceFailure.Capability)]
    [InlineData("mutation", "true", EveFitInstanceFailure.Structure)]
    [InlineData("unknown", "1", EveFitInstanceFailure.Capability)]
    public void ItemFailuresHaveActualFieldPath(string field, string value, EveFitInstanceFailure category)
    {
        var request = JsonNode.Parse(fixture.Request("rifter-example-skills"))!.AsObject();
        request["items"]![0]![field] = JsonNode.Parse(value);
        Reject(request, category, "/items/0/" + field);
    }

    [Fact]
    public void StateDuplicatesInvalidSkillLevelsAndNullElementsFail()
    {
        var request = JsonNode.Parse(fixture.Request("rifter-example-skills"))!.AsObject();
        var item = request["items"]![0]!;
        item["online"] = false; item["active"] = true;
        Reject(request, EveFitInstanceFailure.State, "/items/0/active");
        item["active"] = false; item["overheated"] = true;
        Reject(request, EveFitInstanceFailure.State, "/items/0/overheated");
        item["online"] = true; item["overheated"] = false;
        request["items"]![1]!["id"] = item["id"]!.DeepClone();
        Reject(request, EveFitInstanceFailure.Identity, "/items/1/id");
        request["items"] = new JsonArray((JsonNode?)null);
        Reject(request, EveFitInstanceFailure.Structure, "/items/0");
        request["items"] = new JsonArray();
        foreach (var level in new[] { -1, 6 })
        {
            request["skills"] = new JsonObject { ["2000"] = level };
            Reject(request, EveFitInstanceFailure.State, "/skills/2000");
        }
        request["skills"] = new JsonObject { ["0"] = 1 };
        Reject(request, EveFitInstanceFailure.Identity, "/skills/0");
        request["skills"] = new JsonObject { ["3300"] = 1, ["03300"] = 1 };
        Reject(request, EveFitInstanceFailure.Identity, "/skills/03300");
        request["skills"] = new JsonObject { ["999999"] = 1 };
        Reject(request, EveFitInstanceFailure.Reference, "/skills/999999");
        request["skills"] = new JsonObject { ["587"] = 1 };
        Reject(request, EveFitInstanceFailure.Reference, "/skills/587");
    }

    [Fact]
    public void MetadataAndCollectionBudgetsAreExactAndOmittedCollectionsUseEmptyDefaults()
    {
        var control = InstanceFixture.Control(); var data = control.Admit();
        var request = InstanceFixture.BasicRequest();
        request["id"] = "A" + new string('x', 79);
        request["notes"] = new string('x', 8192); request["folderId"] = new string('x', 120);
        request["name"] = new string('x', 120);
        request["tags"] = new JsonArray(Enumerable.Range(0, 32).Select(i => (JsonNode?)JsonValue.Create("t" + i))
            .ToArray());
        fixture.Plan(InstanceFixture.Bytes(request), data);
        foreach (var (field, length) in new[] { ("id", 81), ("name", 121), ("notes", 8193), ("folderId", 121) })
        {
            var saved = request[field]!.DeepClone(); request[field] = new string('x', length);
            var category = field == "id" ? EveFitInstanceFailure.Identity : EveFitInstanceFailure.Structure;
            Reject(request, category, "/" + field, data); request[field] = saved;
        }
        request["tags"]!.AsArray().Add("overflow");
        Reject(request, EveFitInstanceFailure.Budget, "/tags", data);
        request["tags"] = new JsonArray("same", "same");
        Reject(request, EveFitInstanceFailure.Structure, "/tags/1", data);
        request["tags"] = new JsonArray(new string('x', 81));
        Reject(request, EveFitInstanceFailure.Structure, "/tags/0", data);
        request.Remove("tags"); request.Remove("items");
        Assert.Equal(2, fixture.Plan(InstanceFixture.Bytes(request), data).Instances.Count);
        request["items"] = new JsonArray(Enumerable.Range(0, 129).Select(i => (JsonNode?)new JsonObject
            { ["id"] = "m" + i, ["typeId"] = 20 }).ToArray());
        Reject(request, EveFitInstanceFailure.Budget, "/items", data);
        request.Remove("items");
        request["skills"] = new JsonObject(Enumerable.Range(2000, 1001)
            .Select(i => KeyValuePair.Create<string, JsonNode?>(i.ToString(), JsonValue.Create(0))));
        Reject(request, EveFitInstanceFailure.Budget, "/skills", data);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("{\"id\":\"a\",\"id\":\"b\"}")]
    [InlineData("{\"nested\":{\"x\":1,\"x\":2}}")]
    [InlineData("{\"nested\":1e999}")]
    public void MalformedOrAmbiguousJsonCannotEnterPlan(string json)
    {
        var result = EveFitInstanceAdmission.Compile(Encoding.UTF8.GetBytes(json), fixture.Data);
        Assert.False(result.Succeeded); Assert.Null(result.Plan); Assert.NotNull(result.Error);
        Assert.Contains(result.Error.Category, new[] { EveFitInstanceFailure.Json, EveFitInstanceFailure.Structure });
    }

    private void Reject(JsonObject request, EveFitInstanceFailure category, string path,
        NEngine.Admission.EveStaticData.AdmittedEveStaticData? data = null)
    {
        var result = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data ?? fixture.Data);
        Assert.False(result.Succeeded); Assert.Null(result.Plan);
        Assert.Equal(category, result.Error!.Category); Assert.Equal(path, result.Error.Path);
    }
}
