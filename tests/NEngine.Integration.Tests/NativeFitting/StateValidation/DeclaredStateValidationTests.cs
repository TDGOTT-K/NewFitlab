using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.StateValidation;

public sealed class DeclaredStateValidationTests(FrozenFitReference reference) : IClassFixture<FrozenFitReference>
{
    public static TheoryData<string, ReferenceVariant> Cases => new()
    {
        { "rifter-example-skills", ReferenceVariant.Original },
        { "rifter-example-skills", ReferenceVariant.Offline },
        { "rifter-example-skills", ReferenceVariant.Active },
        { "rifter-example-skills", ReferenceVariant.Overheated },
        { "rifter-example-skills", ReferenceVariant.Reversed },
        { "rifter-example-skills", ReferenceVariant.AllActive },
        { "rifter-example-skills", ReferenceVariant.AllOverheated },
        { "caracal-heavy-example-skills", ReferenceVariant.Original },
        { "caracal-heavy-example-skills", ReferenceVariant.Offline },
        { "caracal-heavy-example-skills", ReferenceVariant.Active },
        { "caracal-heavy-example-skills", ReferenceVariant.Overheated },
        { "caracal-heavy-example-skills", ReferenceVariant.Reversed },
        { "caracal-heavy-example-skills", ReferenceVariant.AllActive },
        { "caracal-heavy-example-skills", ReferenceVariant.AllOverheated },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void TwelveLegalAndTwoRealGyroRejectionsMatchAnalyze(string name, ReferenceVariant variant)
    {
        var bytes = reference.Request(name, variant);
        var plan = reference.Input.Plan(bytes);
        var expected = reference.Qualify(bytes);
        var actual = EveOrdinaryStateValidation.Validate(plan);
        StateAssertions.Issues(expected.Analysis.Errors, actual);
        if (expected.Rejection is null) Assert.Empty(actual);
        else
        {
            Assert.Equal("EVE_COMPILE_COVERAGE", expected.Rejection);
            Assert.Equal(variant == ReferenceVariant.AllActive ? 1 : 2, actual.Count);
            Assert.All(actual, d => Assert.Equal("gyro1", d.InstanceId));
        }
        StateAssertions.Origins(plan, actual);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Resources);
    }
}
