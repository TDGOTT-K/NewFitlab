using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullReference;

internal static class HullSources
{
    // Source records, not an execution trace or a second hull-eligibility implementation.
    internal static object Read(EffectFixture fixture)
    {
        var module = fixture.Plan.Instances.Single(i => i.Id == "module.gyro1");
        var ship = fixture.Plan.Instances.Single(i => i.Id == "ship");
        var explicitValues = fixture.Store.ExplicitAttributes(520);
        var dogma = fixture.Data.TypeDogma.Single(d => d.Record.Id == 520);
        foreach (var value in dogma.Attributes)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(value.Value),
                BitConverter.DoubleToInt64Bits(explicitValues[value.AttributeId]));
            Assert.Equal(BitConverter.DoubleToInt64Bits(value.Value),
                BitConverter.DoubleToInt64Bits(module.Attributes[value.AttributeId].Value));
        }
        return new
        {
            Module = new { module.Id, module.TypeId, module.GroupId, module.CategoryId,
                module.Online, module.TypeSource, ExplicitRecord = dogma.Record,
                ExplicitValues = dogma.Attributes.Select(v => new { v.AttributeId, v.Value,
                    module.Attributes[v.AttributeId].Origin, module.Attributes[v.AttributeId].Source }), },
            Definitions = fixture.Data.Attributes.Where(a => a.Record.Id is 1298 or 1302).ToArray(),
            Ship = new { ship.Id, ship.TypeId, ship.GroupId, ship.CategoryId, ship.TypeSource,
                GroupSource = fixture.Data.Groups.Single(g => g.Record.Id == ship.GroupId).Record },
        };
    }
}
