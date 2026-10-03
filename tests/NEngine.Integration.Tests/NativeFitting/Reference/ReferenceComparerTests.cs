using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.Reference;

public sealed class ReferenceComparerTests(FrozenFitReference reference) : IClassFixture<FrozenFitReference>
{
    [Fact]
    public void NativeComparisonRejectsMissingEdgesAndChangedRootBits()
    {
        var bytes = reference.Request("rifter-example-skills", ReferenceVariant.Original);
        var expected = reference.Qualify(bytes);
        var plan = reference.Input.Plan(bytes);
        var mass = Admit(plan, new("ship", 4));
        ReferenceProjection.Instances(reference, expected.Snapshot!, mass.InstancePlan);
        // This unmodified physical base root agrees even without effects, so success alone is insufficient.
        ReferenceProjection.Roots(expected, mass);
        Assert.ThrowsAny<XunitException>(() => ReferenceProjection.Edges(expected.Snapshot!, mass));
        // Damage multiplier depends on real effects; the strict numeric comparator must detect their loss.
        var damage = Admit(plan, new("module.gun1", 64));
        Assert.ThrowsAny<XunitException>(() => ReferenceProjection.Roots(expected, damage));
    }

    private static AdmittedEveNativeQuery Admit(EveFitInstancePlan plan, StaticAttributeQuery root)
    {
        var result = EveNativeGraphAdmission.Compile(plan, plan.Data, [], [root]);
        Assert.Null(result.Error);
        return Assert.IsType<AdmittedEveNativeQuery>(result.Query);
    }
}
