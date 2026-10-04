using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.OnlineResources;

public sealed class OnlineResourceControls
{
    [Theory]
    [InlineData(11)] [InlineData(12)] [InlineData(13)] [InlineData(2663)]
    public void SingleMarkerNeedsNoDeclaredOnlineEffectAndDifferentTypesUseSameMechanism(int marker)
    {
        var files = Files(marker);
        var types = ApplicationFixture.Rows(files, "types");
        types.Add(InstanceFixture.Type(21, 20)); InstanceFixture.Rows(files, "types", types.ToArray());
        var dogma = ApplicationFixture.Rows(files, "typeDogma");
        var second = (JsonObject)dogma.Single(r => r["_key"]!.GetValue<int>() == 20).DeepClone();
        second["_key"] = 21; dogma.Add(second); InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        var request = ApplicationFixture.Request();
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "b", ["typeId"] = 21 });
        using var fixture = new EffectFixture(files, request);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        var expansions = result.Plan!.Expansions;
        Assert.Equal(new[] { "module.a", "module.b" }, expansions.Select(e => e.SourceId));
        Assert.All(result.Coverage, c => Assert.Equal(marker, c.EffectId));
        Assert.All(expansions, e => Assert.Equal(16, e.EffectId));
        var query = OnlineResourceEdgeTests.Query(result.Plan, [new("ship", 49), new("ship", 15)]);
        var values = query.Evaluate();
        StaticDataFixture.Bits(14, values.Results[0].Value);
        StaticDataFixture.Bits(6, values.Results[1].Value);
        OnlineResourceEdgeTests.Explain(query);
        var ordinary = EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, "module.a", 16);
        Assert.Null(ordinary.Error);
        Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, ordinary.Expansion!.State);
        Assert.Empty(ordinary.Expansion.Edges);
        var other = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), fixture.Data).Plan!;
        var rejected = EveNativeGraphAdmission.CompileExpanded(other, fixture.Data, expansions,
            [new StaticAttributeQuery("ship", 49)]);
        Assert.Null(rejected.Query); Assert.Equal(EveNativeGraphFailure.DataBinding, rejected.Error!.Category);
    }

    [Theory]
    [InlineData(false, false, false, 0)]
    [InlineData(true, false, false, 1)]
    [InlineData(true, true, false, 1)]
    [InlineData(true, true, true, 1)]
    public void OnlyOnlineControlsEmission(bool online, bool active, bool hot, int count)
    {
        var files = Files();
        // Real applicable declarations with no targets isolate the resource emission condition.
        ApplicationFixture.AddEffect(files, 9001, 1,
            EffectFixture.Modifier("otherID", "ItemModifier", 2, 50, 49));
        ApplicationFixture.AddEffect(files, 9002, 5,
            EffectFixture.Modifier("otherID", "ItemModifier", 2, 30, 15));
        ApplicationFixture.SetEffects(files, 20, (12, false), (9001, true), (9002, false));
        var request = ApplicationFixture.Request(online, active, hot);
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        using var fixture = new EffectFixture(files, request);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error); Assert.Empty(result.StateDiagnostics);
        var resources = result.Plan!.Expansions.Where(e => e.EffectId == 16).ToArray();
        Assert.Equal(count, resources.Length);
        Assert.All(result.Plan.Expansions.Where(e => e.EffectId != 16), e => Assert.Empty(e.Edges));
        if (count != 0)
            Assert.Equal(new[] { "module.a.cpu-load", "module.a.power-load" },
                resources[0].Edges.Select(e => e.Id));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ZeroOrMultipleMarkersRejectWithoutPublishingPartialResourcePlan(bool multiple)
    {
        var files = Files();
        if (multiple) ApplicationFixture.AddEffect(files, 13);
        var rows = ApplicationFixture.Rows(files, "typeDogma");
        rows.Single(r => r["_key"]!.GetValue<int>() == 20)["dogmaEffects"] = multiple
            ? new JsonArray(new JsonObject { ["effectID"] = 12, ["isDefault"] = false },
                new JsonObject { ["effectID"] = 13, ["isDefault"] = false }) : new JsonArray();
        InstanceFixture.Rows(files, "typeDogma", rows.ToArray());
        using var fixture = new EffectFixture(files, ApplicationFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal("SLOT_UNSUPPORTED", result.Error!.Code);
        Assert.Equal("instances[2]/onlineResources", result.Error.Path);
        Assert.All(result.Coverage, c => Assert.Equal(EveOrdinaryEffectState.InstallationMarker, c.State));
    }

    [Theory]
    [InlineData(16)] [InlineData(50)] [InlineData(49)] [InlineData(30)] [InlineData(15)]
    public void MissingRequiredDataIsAnExplicitResourceFailure(int missing)
    {
        var files = Files();
        var table = missing == 16 ? "dogmaEffects" : "dogmaAttributes";
        InstanceFixture.Rows(files, table, ApplicationFixture.Rows(files, table)
            .Where(r => r["_key"]!.GetValue<int>() != missing).ToArray());
        if (missing != 16)
        {
            var dogma = ApplicationFixture.Rows(files, "typeDogma");
            foreach (var row in dogma)
                if (row["dogmaAttributes"] is JsonArray attributes)
                    foreach (var attribute in attributes.Where(a => a!["attributeID"]!.GetValue<int>() == missing)
                        .ToArray()) attributes.Remove(attribute);
            InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        }
        using var fixture = new EffectFixture(files, ApplicationFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan);
        Assert.Equal(missing == 16 ? "ONLINE_RESOURCE_EFFECT_MISSING" : "ONLINE_RESOURCE_ATTRIBUTE_MISSING",
            result.Error!.Code);
    }

    [Theory]
    [InlineData(50, false)] [InlineData(30, false)] [InlineData(49, false)] [InlineData(15, false)]
    [InlineData(50, true)] [InlineData(30, true)] [InlineData(49, true)] [InlineData(15, true)]
    public void MissingValueRequiresAnActualDeclaredDefault(int missing, bool declaredDefault)
    {
        var files = Files();
        var dogma = ApplicationFixture.Rows(files, "typeDogma");
        foreach (var row in dogma)
            if (row["dogmaAttributes"] is JsonArray values)
                foreach (var value in values.Where(v => v!["attributeID"]!.GetValue<int>() == missing).ToArray())
                    values.Remove(value);
        InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        if (declaredDefault)
        {
            var attributes = ApplicationFixture.Rows(files, "dogmaAttributes");
            attributes.Single(a => a["_key"]!.GetValue<int>() == missing)["defaultValue"] = 2;
            InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        }
        using var fixture = new EffectFixture(files, ApplicationFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        if (!declaredDefault)
        {
            Assert.Null(result.Plan); Assert.Equal("ONLINE_RESOURCE_VALUE_MISSING", result.Error!.Code);
            return;
        }
        Assert.Null(result.Error);
        var query = OnlineResourceEdgeTests.Query(result.Plan!, [new("ship", 49), new("ship", 15)]);
        var evaluated = query.Evaluate();
        Assert.All(evaluated.Results, r => Assert.Equal(StaticQueryStatus.Success, r.Status));
        OnlineResourceEdgeTests.Explain(query);
    }

    [Fact]
    public void LaterInvalidModuleRetainsFullCoverageButNeverPublishesTheEarlierResourceExpansion()
    {
        var files = Files();
        var types = ApplicationFixture.Rows(files, "types");
        types.Add(InstanceFixture.Type(21, 20)); InstanceFixture.Rows(files, "types", types.ToArray());
        var request = ApplicationFixture.Request();
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "bad", ["typeId"] = 21 });
        using var fixture = new EffectFixture(files, request);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal("SLOT_UNSUPPORTED", result.Error!.Code);
        Assert.Equal("module.a", Assert.Single(result.Coverage).SourceId);
    }

    internal static StaticDataFixture Files(int marker = 12)
    {
        var files = InstanceFixture.Control();
        var attributes = ApplicationFixture.Rows(files, "dogmaAttributes");
        attributes.AddRange(new[] { 50, 49, 30, 15 }.Select(id => InstanceFixture.Attribute(id)));
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        InstanceFixture.Rows(files, "dogmaEffects", EffectFixture.Effect(marker, []), EffectFixture.Effect(16, []));
        var dogma = ApplicationFixture.Rows(files, "typeDogma");
        dogma.RemoveAll(r => r["_key"]!.GetValue<int>() is 10 or 20);
        dogma.Add(InstanceFixture.Dogma(10, (49, 0), (15, 0)));
        dogma.Add(InstanceFixture.Dogma(20, (50, 7), (30, 3)));
        InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        ApplicationFixture.SetEffects(files, 20, (marker, false));
        return files;
    }
}
