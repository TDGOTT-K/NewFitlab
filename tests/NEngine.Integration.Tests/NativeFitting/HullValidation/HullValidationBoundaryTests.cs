using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullValidation;

public sealed class HullValidationBoundaryTests
{
    [Fact]
    public void Rejections_accumulate_in_request_order_and_source_fault_keeps_only_checked_prefix()
    {
        var files = InstanceFixture.Control();
        InstanceFixture.Rows(files, "dogmaUnits", Unit(1), Unit(115), Unit(116));
        var definition = InstanceFixture.Attribute(161, 115); definition["name"] = "canFitShipGroupControl";
        var definitions = NEngine.Integration.Tests.EveStaticData.StaticDataFixture
            .Lines(files.Content[NEngine.Integration.Tests.EveStaticData.StaticDataFixture.MainPath("dogmaAttributes")])
            .Select(line => JsonNode.Parse(line)!.AsObject()).Where(d => d["_key"]!.GetValue<int>() != 161)
            .Append(definition).ToArray();
        InstanceFixture.Rows(files, "dogmaAttributes", definitions);
        InstanceFixture.Rows(files, "types", InstanceFixture.Type(1373, 1), InstanceFixture.Type(10, 10),
            InstanceFixture.Type(20, 20), InstanceFixture.Type(21, 20), InstanceFixture.Type(30, 30));
        InstanceFixture.Rows(files, "typeDogma", InstanceFixture.Dogma(1373,
            (192, 2), (1267, 10), (1277, 0.5), (458, 20000)), InstanceFixture.Dogma(10),
            InstanceFixture.Dogma(20, (161, 11)), InstanceFixture.Dogma(21, (161, 0)),
            InstanceFixture.Dogma(30, (161, 0)));
        var request = InstanceFixture.BasicRequest();
        request["items"] = new JsonArray(Item("z", 20, charge: true), Item("a", 20), Item("f", 21), Item("tail", 20));
        var plan = HullValidationAssertions.Plan(files, request);
        var result = EveOrdinaryHullValidation.Validate(plan);
        HullValidationAssertions.Identity(plan, result, files);
        Assert.Equal(EveOrdinaryHullStatus.SourceFault, result.Status);
        Assert.Equal(new[] { "z", "a" }, result.Diagnostics.Select(d => d.InstanceId));
        Assert.Equal(new[] { 2, 4 }, result.CheckedModules.Select(m => m.InstanceIndex));
        Assert.NotNull(result.SourceFault);
        Assert.Equal("f", result.SourceFault.InstanceId); Assert.Equal(2, result.SourceFault.ModuleIndex);
        Assert.Equal(5, result.SourceFault.InstanceIndex);
        Assert.DoesNotContain(result.CheckedModules, m => m.InstanceId == "tail");
        // The interleaved charge's illegal rule is outside this category7 inspection.
        request["items"]!.AsArray().RemoveAt(2);
        plan = HullValidationAssertions.Plan(files, request);
        result = EveOrdinaryHullValidation.Validate(plan);
        Assert.Equal(EveOrdinaryHullStatus.Rejected, result.Status);
        Assert.Null(result.SourceFault);
        Assert.Equal(new[] { "z", "a", "tail" }, result.Diagnostics.Select(d => d.InstanceId));
        HullValidationAssertions.Identity(plan, result, files);
    }

    [Theory]
    [InlineData("canFitShipGroupWhatever", 115, 10, EveOrdinaryHullStatus.LimitedComplete)]
    [InlineData("canFitShipTypeWhatever", 116, 10, EveOrdinaryHullStatus.LimitedComplete)]
    [InlineData("fitsToShipType", 116, 11, EveOrdinaryHullStatus.Rejected)]
    [InlineData("fitsToShipTypeSuffix", 115, 0, EveOrdinaryHullStatus.LimitedComplete)]
    [InlineData("CanFitShipGroup1", 115, 0, EveOrdinaryHullStatus.LimitedComplete)]
    [InlineData("canFitShipGroupWhatever", 116, 10, EveOrdinaryHullStatus.SourceFault)]
    public void Recognition_uses_ordinal_names_and_units_not_sample_attribute_ids(string name, int unit,
        int value, EveOrdinaryHullStatus status)
    {
        var files = InstanceFixture.Control();
        InstanceFixture.Rows(files, "dogmaUnits", Unit(1), Unit(115), Unit(116));
        var rows = NEngine.Integration.Tests.EveStaticData.StaticDataFixture
            .Lines(files.Content[NEngine.Integration.Tests.EveStaticData.StaticDataFixture.MainPath("dogmaAttributes")])
            .Select(line => JsonNode.Parse(line)!.AsObject()).ToArray();
        var row = rows.Single(d => d["_key"]!.GetValue<int>() == 161);
        row["name"] = name; row["unitID"] = unit;
        InstanceFixture.Rows(files, "dogmaAttributes", rows);
        InstanceFixture.Rows(files, "typeDogma", InstanceFixture.Dogma(1373,
            (192, 2), (1267, 10), (1277, 0.5), (458, 20000)), InstanceFixture.Dogma(10),
            InstanceFixture.Dogma(20, (161, value)), InstanceFixture.Dogma(30));
        var plan = HullValidationAssertions.Plan(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryHullValidation.Validate(plan);
        Assert.Equal(status, result.Status);
        HullValidationAssertions.Identity(plan, result, files);
    }

    private static JsonObject Unit(int id) => new() { ["_key"] = id, ["name"] = "Unit" + id };
    private static JsonObject Item(string id, int type, bool charge = false)
    {
        var item = new JsonObject { ["id"] = id, ["typeId"] = type };
        if (charge) item["chargeTypeId"] = 30;
        return item;
    }
}
