using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Input;

public sealed class InstanceSourceAndSkillTests
{
    [Theory]
    [InlineData(963)]
    [InlineData(1305)]
    public void SpecialHullsAreNotAdmittedAsOrdinaryShips(int group)
    {
        var data = InstanceFixture.Control();
        var type = data.Row("types", 1); type["groupID"] = group; data.Row("types", type, 1); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.Capability, "/shipTypeId");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void DynamicOrMalformedRawTypeFlagCannotBeIgnored(int index)
    {
        var data = InstanceFixture.Control(); var type = data.Row("types", index);
        type["isDynamicType"] = true; data.Row("types", type, index); data.Seal();
        var request = InstanceFixture.BasicRequest(); request["skills"] = new JsonObject { ["2000"] = 0 };
        var path = index == 1 ? "/shipTypeId" : index == 2 ? "/items/0/typeId"
            : index == 3 ? "/items/0/chargeTypeId" : "/skills/2000";
        Reject(data, request, EveFitInstanceFailure.Capability, path);
        type["isDynamicType"] = "true"; data.Row("types", type, index); data.Seal();
        Reject(data, request, EveFitInstanceFailure.DataSource, path);
    }

    [Theory]
    [InlineData(192, -1)]
    [InlineData(192, 0.5)]
    [InlineData(192, 100001)]
    [InlineData(1267, 0)]
    [InlineData(1277, -1)]
    [InlineData(458, 0)]
    public void CharacterValuesAreExplicitAndFollowFrozenQualification(int attribute, double value)
    {
        var data = InstanceFixture.Control();
        var row = data.Row("typeDogma");
        var target = row["dogmaAttributes"]!.AsArray().Single(a => a!["attributeID"]!.GetValue<int>() == attribute)!;
        target["value"] = value; data.Row("typeDogma", row); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource,
            "/data/typeDogma/1373/" + attribute);
    }

    [Fact]
    public void CharacterTypeDefinitionUnitAndExplicitSourceAreRequired()
    {
        var data = InstanceFixture.Control(); var row = data.Row("typeDogma");
        row["dogmaAttributes"]!.AsArray().RemoveAt(0); data.Row("typeDogma", row); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource, "/data/typeDogma/1373/192");
        data = InstanceFixture.Control(); var definition = data.Row("dogmaAttributes");
        definition["unitID"] = 1; data.Row("dogmaAttributes", definition); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource, "/data/typeDogma/1373/192");
        data = InstanceFixture.Control(); var type = data.Row("types");
        type["groupID"] = 10; data.Row("types", type); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource, "/data/types/1373/groupID");
        data = InstanceFixture.Control(); var lines = StaticDataFixture.Lines(data.Content[StaticDataFixture.MainPath(
            "dogmaAttributes")]);
        data.Set("dogmaAttributes", string.Join("\n", lines.Skip(1)));
        row = data.Row("typeDogma"); row["dogmaAttributes"]!.AsArray().RemoveAt(0);
        data.Row("typeDogma", row); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource, "/data/typeDogma/1373/192");
        data = InstanceFixture.Control();
        data.Set("types", string.Join("\n", StaticDataFixture.Lines(data.Content[StaticDataFixture.MainPath("types")])
            .Skip(1)));
        data.Set("typeDogma", string.Join("\n", StaticDataFixture.Lines(
            data.Content[StaticDataFixture.MainPath("typeDogma")]).Skip(1))); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.Reference, "/data/types/1373");
    }

    [Fact]
    public void CharacterCountCastsNegativeZeroButTypePropertiesKeepFirstExplicitBitsAndPosition()
    {
        var data = InstanceFixture.Control(); var row = data.Row("typeDogma");
        row["dogmaAttributes"]![0]!["value"] = -0.0; data.Row("typeDogma", row);
        var type = data.Row("types", 2); type["capacity"] = 0.0; type["volume"] = 7.0; type["mass"] = 2.0;
        data.Row("types", type, 2);
        InstanceFixture.Rows(data, "typeDogma", row, InstanceFixture.Dogma(10),
            InstanceFixture.Dogma(20, (4, 2), (38, -0.0), (182, -0.0)), InstanceFixture.Dogma(30));
        data.Seal(); var plan = Plan(data, InstanceFixture.BasicRequest());
        var module = plan.Instances[2];
        StaticDataFixture.Bits(0.0, plan.Instances[0].Attributes[192].Value);
        StaticDataFixture.Bits(-0.0, module.Attributes[38].Value);
        Assert.Equal(new[] { 4, 38, 182, 161 }, module.Attributes.Keys);
        Assert.Equal("typeDogma:20:38", module.Attributes[38].Origin);
        Assert.Equal("types:20:volume", module.Attributes[161].Origin);
        Assert.Empty(module.RequiredSkills);
        type["capacity"] = 1.0; data.Row("types", type, 2); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource, "/data/types/20/capacity");
        type["capacity"] = -1.0; data.Row("types", type, 2); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource, "/data/types/20/capacity");
    }

    [Theory]
    [InlineData(2000.5, 1)]
    [InlineData(-1, 1)]
    [InlineData(2147483648, 1)]
    [InlineData(2000, -1)]
    [InlineData(2000, 6)]
    [InlineData(2000, 0.5)]
    public void RequiredSkillPairsRejectInvalidIntegersAndLevels(double skill, double level)
    {
        var data = InstanceFixture.Control(); var row = data.Row("typeDogma");
        InstanceFixture.Rows(data, "typeDogma", row, InstanceFixture.Dogma(10),
            InstanceFixture.Dogma(20, (182, skill), (277, level)), InstanceFixture.Dogma(30)); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource, "/data/typeDogma/20/182");
    }

    [Fact]
    public void RequiredSkillPairsRejectMissingLevelRepeatedSkillAndMissingType()
    {
        foreach (var values in new[] { new[] { (182, 2000.0) }, new[] { (182, 2000.0), (277, 1.0),
            (183, 2000.0), (278, 1.0) }, new[] { (182, 9999.0), (277, 1.0) } })
        {
            var data = InstanceFixture.Control(); var row = data.Row("typeDogma");
            InstanceFixture.Rows(data, "typeDogma", row, InstanceFixture.Dogma(10),
                InstanceFixture.Dogma(20, values), InstanceFixture.Dogma(30)); data.Seal();
            var result = EveFitInstanceAdmission.Compile(
                InstanceFixture.Bytes(InstanceFixture.BasicRequest()), data.Admit());
            Assert.Null(result.Plan); Assert.NotNull(result.Error);
            Assert.StartsWith("/data/typeDogma/20/", result.Error.Path);
            Assert.Contains(result.Error.Category, new[] { EveFitInstanceFailure.DataSource,
                EveFitInstanceFailure.Reference });
        }
    }

    [Fact]
    public void SixPairOrderRequestOrderCyclesSharedPrerequisitesAndDiagnosticsMatchFrozenRules()
    {
        var data = InstanceFixture.Control(6); var character = data.Row("typeDogma");
        InstanceFixture.Rows(data, "typeDogma", character, InstanceFixture.Dogma(10),
            InstanceFixture.Dogma(20, (1290, 2005), (1288, 0), (1289, 2004), (1287, 1), (1285, 2003), (1286, 1),
                (184, 2002), (279, 1), (183, 2001), (278, 1), (182, 2000), (277, 2)),
            InstanceFixture.Dogma(30, (182, 2000), (277, 2)),
            InstanceFixture.Dogma(2000, (182, 2001), (277, 3)),
            InstanceFixture.Dogma(2001, (182, 2000), (277, 2))); data.Seal();
        var request = InstanceFixture.BasicRequest();
        request["skills"] = new JsonObject { ["2002"] = 5, ["2001"] = 1 };
        var plan = Plan(data, request);
        Assert.Equal(Enumerable.Range(2000, 6), plan.Instances[2].RequiredSkills.Keys);
        Assert.Equal(new[] { 2002, 2001, 2000, 2003, 2004, 2005 }, plan.Instances.Skip(4).Select(i => i.TypeId));
        Assert.Equal(10, plan.Instances.Count);
        Assert.All(plan.Instances.Skip(4), skill =>
        {
            Assert.Equal(16, skill.CategoryId); Assert.Equal("pilot", skill.LocationId);
            var explicitLevel = request["skills"]![skill.TypeId.ToString()] is not null;
            Assert.Equal(explicitLevel ? "pilot_skill_level" : "omitted_skill_policy_untrained",
                skill.Attributes[280].Origin);
            StaticDataFixture.Bits(explicitLevel ? request["skills"]![skill.TypeId.ToString()]!.GetValue<int>() : 0,
                skill.Attributes[280].Value);
        });
        Assert.Contains(plan.Diagnostics, d => d.InstanceId == "module.a" && d.SkillTypeId == 2000
            && d.ActualLevel == 0 && d.RequiredLevel == 2);
        Assert.Contains(plan.Diagnostics, d => d.InstanceId == "skill.2001" && d.SkillTypeId == 2000);
        Assert.DoesNotContain(plan.Diagnostics, d => d.InstanceId == "skill.2000");
        Assert.DoesNotContain(plan.Diagnostics, d => d.SkillTypeId == 2005);
    }

    [Theory]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    public void DistinctReachableSkillBudgetIncludesRecursivePrerequisites(int count, bool succeeds)
    {
        var data = InstanceFixture.Control(count); var character = data.Row("typeDogma");
        var rows = new List<JsonObject> { character, InstanceFixture.Dogma(10), InstanceFixture.Dogma(20),
            InstanceFixture.Dogma(30) };
        rows.AddRange(Enumerable.Range(2000, count).Select(id => id == 2000 + count - 1
            ? InstanceFixture.Dogma(id) : InstanceFixture.Dogma(id, (182, id + 1), (277, 1))));
        InstanceFixture.Rows(data, "typeDogma", rows.ToArray()); data.Seal();
        var request = InstanceFixture.BasicRequest(); request["skills"] = new JsonObject { ["2000"] = 0 };
        var result = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Admit());
        Assert.Equal(succeeds, result.Succeeded);
        if (succeeds)
        {
            Assert.Null(result.Error); Assert.Equal(1004, result.Plan!.Instances.Count);
            Assert.Equal(Enumerable.Range(2000, count), result.Plan.Instances.Skip(4).Select(i => i.TypeId));
        }
        else
        {
            Assert.Null(result.Plan); Assert.Equal(EveFitInstanceFailure.Budget, result.Error!.Category);
            Assert.Equal("/skills/3000", result.Error.Path);
        }
    }

    [Fact]
    public void MissingDogmaIsEmptyButMissingNeededPropertyDefinitionIsNotInvented()
    {
        var data = InstanceFixture.Control();
        InstanceFixture.Rows(data, "typeDogma", data.Row("typeDogma")); data.Seal();
        var plan = Plan(data, InstanceFixture.BasicRequest());
        Assert.Empty(plan.Instances[2].Attributes); Assert.Empty(plan.Instances[2].RequiredSkills);
        var definitionLines = StaticDataFixture.Lines(data.Content[StaticDataFixture.MainPath("dogmaAttributes")]);
        data.Set("dogmaAttributes", string.Join("\n", definitionLines.Where(line =>
            JsonNode.Parse(line)!["_key"]!.GetValue<int>() != 38)));
        var type = data.Row("types", 2); type["capacity"] = 1; data.Row("types", type, 2); data.Seal();
        Reject(data, InstanceFixture.BasicRequest(), EveFitInstanceFailure.DataSource, "/data/types/20/capacity");
    }

    private static EveFitInstancePlan Plan(StaticDataFixture data, JsonObject request)
    {
        var result = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Admit());
        Assert.Null(result.Error); return Assert.IsType<EveFitInstancePlan>(result.Plan);
    }
    private static void Reject(StaticDataFixture data, JsonObject request, EveFitInstanceFailure category, string path)
    {
        var result = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Admit());
        Assert.Null(result.Plan); Assert.Equal(category, result.Error!.Category); Assert.Equal(path, result.Error.Path);
        if (result.Error.Source is { } source) Assert.NotEmpty(source.Sources);
    }
}
