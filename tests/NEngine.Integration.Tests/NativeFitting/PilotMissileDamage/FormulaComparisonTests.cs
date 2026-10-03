using System.Reflection;
using System.Text;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Integration.Tests.NativeFitting.Reference;
using NEngine.Kernel.Attributes;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.PilotMissileDamage;

public sealed class FormulaComparisonTests
{
    [Fact]
    public void FormulaIdentityEncodesAllFieldsAndKeepsOriginalNullByte()
    {
        var formula = new AttributeFormula(FormulaOp.Slot, Reference: new("pilot", 212), RequirePositive: true);
        var original = Encode(formula);
        Assert.Equal(new byte[] { 0 }, Encode(null));
        foreach (var changed in new[]
        {
            formula with { Operation = FormulaOp.Constant }, formula with { Constant = -0.0 },
            formula with { Reference = null }, formula with { Reference = new("ship", 212) },
            formula with { Reference = new("pilot", 114) }, formula with { RequirePositive = false },
            formula with { Arguments = new[] { formula } },
        }) Assert.False(original.SequenceEqual(Encode(changed)));
    }

    private static byte[] Encode(AttributeFormula? formula)
    {
        var type = typeof(EveNativeGraphAdmission).Assembly.GetType(
            "NEngine.Admission.NativeFitting.EveNativeGraphIdentity", true)!;
        var method = type.GetMethod("Formula", BindingFlags.Static | BindingFlags.NonPublic)!;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        method.Invoke(null, [writer, formula]);
        return stream.ToArray();
    }

    [Fact]
    public void StrictFormulaComparisonRejectsEveryFixedReferenceFieldMutation()
    {
        var expected = new DogmaFormula
            { Operation = "reference", ItemId = "pilot", AttributeId = 212, RequirePositive = true };
        var actual = new AttributeFormula(FormulaOp.Slot, Reference: new("pilot", 212), RequirePositive: true);
        ReferenceProjection.Formula(expected, actual);
        foreach (var changed in new[]
        {
            actual with { Operation = FormulaOp.Constant },
            actual with { Constant = 1 },
            actual with { Reference = new("ship", 212) },
            actual with { Reference = new("pilot", 114) },
            actual with { RequirePositive = false },
            actual with { Arguments = new[] { actual } },
        })
            Assert.ThrowsAny<XunitException>(() => ReferenceProjection.Formula(expected, changed));
        Assert.ThrowsAny<XunitException>(() => ReferenceProjection.Formula(expected, null));
        Assert.ThrowsAny<XunitException>(() => ReferenceProjection.Formula(null, actual));
        ReferenceProjection.Formula(null, null);
    }
}
