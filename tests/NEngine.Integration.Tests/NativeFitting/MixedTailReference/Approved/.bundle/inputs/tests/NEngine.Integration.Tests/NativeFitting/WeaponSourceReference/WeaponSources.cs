using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

internal static class WeaponSources
{
    // Raw source inventory, not a trace of which values the failed evaluator reached.
    internal static object Read(WeaponFixture fixture, EveFitRequest request)
        => request.Items.Where(i => i.ChargeTypeId.HasValue).Select(item => new
        {
            item.Id, item.TypeId, item.ChargeTypeId, item.Online,
            Module = Pair(fixture, "module." + item.Id),
            Charge = Pair(fixture, "charge." + item.Id),
        }).ToArray();

    private static object Pair(WeaponFixture fixture, string id)
    {
        var node = fixture.Plan.Instances.Single(i => i.Id == id);
        var dogma = fixture.Data.TypeDogma.Single(d => d.Record.Id == node.TypeId);
        var explicitValues = fixture.Store.ExplicitAttributes(node.TypeId);
        var attributes = new[] { 604, 605, 606, 609, 610, 128, 51, 64, 114, 116, 117, 118 }
            .Where(explicitValues.ContainsKey).Select(attribute =>
            {
                var raw = fixture.Store.Attribute(node.TypeId, attribute);
                var instance = node.Attributes[attribute];
                StaticDataFixture.Bits(raw.Value, instance.Value);
                Assert.Equal($"typeDogma:{node.TypeId}:{attribute}", instance.Origin);
                return new { AttributeId = attribute, Raw = raw, Instance = instance,
                    Definition = fixture.Plan.Definitions.Single(a => a.Record.Id == attribute) };
            }).ToArray();
        return new
        {
            node.Id, node.TypeId, node.GroupId, node.CategoryId, node.Online, node.TypeSource,
            Group = fixture.Data.Groups.Single(g => g.Record.Id == node.GroupId),
            Category = fixture.Data.Categories.Single(g => g.Record.Id == node.CategoryId),
            DogmaRecord = dogma.Record, Effects = dogma.Effects,
            DefaultEffects = dogma.Effects.Where(e => e.IsDefault).ToArray(), Attributes = attributes,
        };
    }
}
