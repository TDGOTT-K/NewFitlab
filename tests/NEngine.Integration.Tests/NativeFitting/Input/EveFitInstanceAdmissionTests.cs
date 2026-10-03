using System.Text;
using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Input;

public sealed class EveFitInstanceAdmissionTests(InstanceFixture fixture) : IClassFixture<InstanceFixture>
{
    [Theory]
    [InlineData("rifter-example-skills", 16)]
    [InlineData("rifter-all-skills", 520)]
    [InlineData("caracal-heavy-example-skills", 19)]
    [InlineData("caracal-heavy-all-skills", 523)]
    public void AllFrozenInstancesMatchFieldsOrderBitsAndOrigins(string name, int count)
    {
        var bytes = fixture.Request(name);
        var plan = fixture.Plan(bytes);
        var snapshotBytes = File.ReadAllBytes(Path.Combine(fixture.Fixtures, name + ".snapshot.json"));
        using var snapshot = JsonDocument.Parse(snapshotBytes);
        var graph = snapshot.RootElement.GetProperty("graph");
        Assert.Equal(count, plan.Instances.Count);
        Compare(graph, plan);
        Assert.Equal(StaticDataFixture.Hash(bytes), plan.InputSha256);
        Assert.Same(fixture.Data, plan.Data);
        Assert.Equal(fixture.Original.Binding, plan.Binding);
        Assert.Equal(fixture.Data.SubsetSha256, plan.SubsetSha256);
        Assert.Equal(fixture.Data.SourceManifestSha256, plan.SourceManifestSha256);
        CompareDefinitions(plan);
        using var request = JsonDocument.Parse(bytes);
        var states = plan.DeclaredStates.ToDictionary(s => s.InstanceId);
        foreach (var item in request.RootElement.GetProperty("items").EnumerateArray())
        {
            var state = states["module." + item.GetProperty("id").GetString()];
            Assert.Equal(item.GetProperty("active").GetBoolean(), state.Active);
            Assert.Equal(item.GetProperty("slotIndex").GetInt32(), state.SlotIndex);
        }
        Assert.Equal(EveFitPendingStatus.Pending, plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Resources);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ActivationApplicability);
    }

    [Fact]
    public void LegalItemReorderRegeneratesExpectedGraphWithIndependentFrozenStore()
    {
        var input = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(fixture.Request("rifter-all-skills")));
        input.Items.Reverse();
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(input, options);
        var plan = fixture.Plan(bytes);
        var directory = Path.Combine(StaticDataFixture.Root, ".tools/T114-reordered", Guid.NewGuid().ToString("N"));
        var store = fixture.Store(directory);
        var compiled = new EveFitting(store).Compile(input);
        var expected = compiled.ExportGraph();
        using var json = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(expected, options));
        Compare(json.RootElement.GetProperty("graph"), plan);
        Assert.Equal("module." + input.Items[0].Id, plan.Instances[2].Id);
    }

    [Fact]
    public void InputOutputAndSameTypeInstancesHaveIndependentOwnership()
    {
        var bytes = fixture.Request("rifter-all-skills");
        var plan = fixture.Plan(bytes);
        var hash = plan.InputSha256;
        Array.Fill(bytes, (byte)0);
        Assert.Equal(hash, plan.InputSha256);
        Assert.Empty(typeof(EveFitInstancePlan).GetConstructors());
        Assert.Empty(typeof(EveFitInstance).GetConstructors());
        Assert.DoesNotContain(typeof(EveFitInstance).GetProperties(), p => p.Name == "Active");
        Assert.All(typeof(EveFitInstance).GetProperties(), p => Assert.Null(p.SetMethod));
        var first = plan.Instances.Single(i => i.Id == "module.gun1");
        var second = plan.Instances.Single(i => i.Id == "module.gun2");
        Assert.Equal(first.TypeId, second.TypeId);
        Assert.NotSame(first.Attributes, second.Attributes);
        Assert.NotSame(first.RequiredSkills, second.RequiredSkills);
        var charges = plan.Instances.Where(i => i.Id.StartsWith("charge.", StringComparison.Ordinal))
            .Take(2).ToArray();
        Assert.Equal(charges[0].TypeId, charges[1].TypeId);
        Assert.NotSame(charges[0].Attributes, charges[1].Attributes);
        Assert.Throws<NotSupportedException>(
            () => ((IDictionary<int, EveFitInstanceValue>)first.Attributes).Clear());
        Assert.Throws<NotSupportedException>(() => ((IDictionary<int, int>)first.RequiredSkills).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveFitInstance>)plan.Instances).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<string>)plan.Tags).Add("poison"));
        Assert.NotEmpty(second.Attributes); Assert.NotEmpty(charges[1].Attributes);
    }

    private void CompareDefinitions(EveFitInstancePlan plan)
    {
        Assert.Equal(fixture.Data.Attributes.Count, plan.Definitions.Count);
        foreach (var (expected, actual) in fixture.Data.Attributes.Zip(plan.Definitions))
        {
            Assert.Equal(expected.Record.Id, actual.Record.Id); Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.UnitId, actual.UnitId);
            StaticDataFixture.Bits(expected.DefaultValue, actual.DefaultValue);
            Assert.Equal(expected.Stackable, actual.Stackable);
            Assert.Equal(expected.MinAttributeId, actual.MinAttributeId);
            Assert.Equal(expected.MaxAttributeId, actual.MaxAttributeId); Assert.Same(expected.Record, actual.Record);
        }
    }

    internal static void Compare(JsonElement graph, EveFitInstancePlan plan)
    {
        var expected = graph.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(expected.Length, plan.Instances.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            var row = expected[index]; var actual = plan.Instances[index];
            Assert.Equal(row.GetProperty("id").GetString(), actual.Id);
            Assert.Equal(row.GetProperty("typeId").GetInt32(), actual.TypeId);
            Assert.Equal(row.GetProperty("groupId").GetInt32(), actual.GroupId);
            Assert.Equal(row.GetProperty("categoryId").GetInt32(), actual.CategoryId);
            Assert.Equal(row.GetProperty("ownerId").GetString(), actual.OwnerId);
            Assert.Equal(row.GetProperty("shipId").GetString(), actual.ShipId);
            Assert.Equal(row.GetProperty("locationId").GetString(), actual.LocationId);
            Assert.Equal(row.GetProperty("otherId").GetString(), actual.OtherId);
            Assert.Equal(row.GetProperty("online").GetBoolean(), actual.Online);
            Assert.Equal(row.GetProperty("overheated").GetBoolean(), actual.Overheated);
            var required = row.GetProperty("requiredSkills").EnumerateObject().ToArray();
            Assert.Equal(required.Select(p => int.Parse(p.Name)), actual.RequiredSkills.Keys);
            Assert.Equal(required.Select(p => p.Value.GetInt32()), actual.RequiredSkills.Values);
            var values = row.GetProperty("attributes").EnumerateObject().ToArray();
            Assert.Equal(values.Select(p => int.Parse(p.Name)), actual.Attributes.Keys);
            foreach (var value in values)
            {
                var attribute = actual.Attributes[int.Parse(value.Name)];
                StaticDataFixture.Bits(value.Value.GetProperty("value").GetDouble(), attribute.Value);
                Assert.Equal(value.Value.GetProperty("origin").GetString(), attribute.Origin);
                Assert.NotEmpty(attribute.Source.Sources);
                Assert.Equal(actual.TypeId == 0 ? 1373 : actual.TypeId, attribute.Source.Id);
            }
            if (actual.TypeId != 0) Assert.Equal(actual.TypeId, actual.TypeSource!.Id);
        }
        // Snapshot definitions are a crop. Verify each against the complete admitted collection.
        foreach (var row in graph.GetProperty("definitions").EnumerateObject())
        {
            var actual = plan.Definitions.Single(a => a.Record.Id == int.Parse(row.Name));
            var value = row.Value;
            Assert.Equal(value.GetProperty("name").GetString(), actual.Name);
            Assert.Equal(value.GetProperty("unitId").ValueKind == JsonValueKind.Null
                ? (int?)null : value.GetProperty("unitId").GetInt32(), actual.UnitId);
            StaticDataFixture.Bits(value.GetProperty("defaultValue").ValueKind == JsonValueKind.Null
                ? null : value.GetProperty("defaultValue").GetDouble(), actual.DefaultValue);
            Assert.Equal(value.GetProperty("stackable").GetBoolean(), actual.Stackable);
            Assert.Equal(StaticDataFixture.OptionalId(value, "minAttributeId"), actual.MinAttributeId);
            Assert.Equal(StaticDataFixture.OptionalId(value, "maxAttributeId"), actual.MaxAttributeId);
        }
    }
}
