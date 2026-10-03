using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Reference;

internal static class ReferenceTrace
{
    internal static void Equal(DogmaTrace expected, DogmaTrace actual)
    {
        Assert.Equal(expected.Key, actual.Key); Assert.Equal(expected.AttributeId, actual.AttributeId);
        Assert.Equal(expected.Name, actual.Name); Assert.Equal(expected.UnitId, actual.UnitId);
        Assert.Equal(expected.Origin, actual.Origin); Assert.Equal(expected.Dependencies, actual.Dependencies);
        StaticDataFixture.Bits(expected.BaseValue, actual.BaseValue);
        StaticDataFixture.Bits(expected.Value, actual.Value);
        Assert.Equal(expected.Steps.Count, actual.Steps.Count);
        for (var i = 0; i < expected.Steps.Count; i++)
        {
            var e = expected.Steps[i]; var a = actual.Steps[i];
            Assert.Equal(e.ModifierId, a.ModifierId); Assert.Equal(e.EffectId, a.EffectId);
            Assert.Equal(e.SourceId, a.SourceId); Assert.Equal(e.Operation, a.Operation);
            StaticDataFixture.Bits(e.SourceValue, a.SourceValue); StaticDataFixture.Bits(e.Penalty, a.Penalty);
            StaticDataFixture.Bits(e.Before, a.Before); StaticDataFixture.Bits(e.After, a.After);
            Formula(e.Formula, a.Formula);
        }
    }

    private static void Formula(DogmaFormula? expected, DogmaFormula? actual)
    {
        if (expected is null) { Assert.Null(actual); return; }
        Assert.NotNull(actual); Assert.Equal(expected.Operation, actual.Operation);
        StaticDataFixture.Bits(expected.Constant, actual.Constant);
        Assert.Equal(expected.ItemId, actual.ItemId); Assert.Equal(expected.AttributeId, actual.AttributeId);
        Assert.Equal(expected.RequirePositive, actual.RequirePositive);
        Assert.Equal(expected.Arguments.Count, actual.Arguments.Count);
        for (var i = 0; i < expected.Arguments.Count; i++) Formula(expected.Arguments[i], actual.Arguments[i]);
    }
}
