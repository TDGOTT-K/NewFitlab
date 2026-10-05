using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponReloadPreconditions;

public sealed class ReloadPreconditionBarrierTests
{
    [Theory]
    [InlineData(53, 10)]
    [InlineData(1986, 6995)]
    [InlineData(4060, 8037)]
    public void Actual_special_defaults_keep_the_original_capability_rejection(int group, int effect)
    {
        var plan = WeaponSourceFixture.Plan(ChargeStructureFixture.Files(group, defaults: [effect]));
        Check(plan, EveOrdinaryChargeBarrier.DefaultEffect);
    }

    [Theory]
    [InlineData(512, 30, 0, EveOrdinaryChargeBarrier.Defender)]
    [InlineData(20, 88, 0, EveOrdinaryChargeBarrier.Defender)]
    [InlineData(20, 30, 6422, EveOrdinaryChargeBarrier.Disruption)]
    [InlineData(20, 30, 6427, EveOrdinaryChargeBarrier.Sensor)]
    [InlineData(20, 30, 4559, EveOrdinaryChargeBarrier.Tracking)]
    [InlineData(1699, 30, 0, EveOrdinaryChargeBarrier.Flex)]
    [InlineData(1700, 30, 0, EveOrdinaryChargeBarrier.Flex)]
    [InlineData(4807, 30, 0, EveOrdinaryChargeBarrier.Breacher)]
    [InlineData(862, 30, 0, EveOrdinaryChargeBarrier.Bomb)]
    [InlineData(76, 30, 0, EveOrdinaryChargeBarrier.CapacitorInjector)]
    [InlineData(1156, 30, 0, EveOrdinaryChargeBarrier.AncillaryRepair)]
    [InlineData(1199, 30, 0, EveOrdinaryChargeBarrier.AncillaryRepair)]
    [InlineData(1697, 30, 0, EveOrdinaryChargeBarrier.AncillaryRepair)]
    [InlineData(1698, 30, 0, EveOrdinaryChargeBarrier.AncillaryRepair)]
    [InlineData(899, 30, 0, EveOrdinaryChargeBarrier.FocusedInterdiction)]
    [InlineData(1770, 30, 0, EveOrdinaryChargeBarrier.CommandBurst)]
    [InlineData(481, 30, 0, EveOrdinaryChargeBarrier.Probe)]
    [InlineData(589, 30, 0, EveOrdinaryChargeBarrier.DeployedProbe)]
    [InlineData(483, 30, 0, EveOrdinaryChargeBarrier.MiningCrystal)]
    [InlineData(20, 4808, 0, EveOrdinaryChargeBarrier.BreacherCharge)]
    public void Reload_preconditions_do_not_bypass_any_existing_special_family(int group, int charge,
        int effect, EveOrdinaryChargeBarrier barrier)
    {
        var plan = WeaponSourceFixture.Plan(ChargeStructureFixture.Files(group, charge,
            extra: effect == 0 ? [] : [effect]));
        Check(plan, barrier);
    }

    private static void Check(EveFitInstancePlan plan, EveOrdinaryChargeBarrier barrier)
    {
        foreach (var result in new[] { EveOrdinaryChargeValidation.Validate(plan),
            EveOrdinaryChargeValidation.ValidateWithWeaponSources(plan) })
        {
            Assert.Same(plan, result.Plan);
            Assert.Equal(EveOrdinaryChargeStatus.Unsupported, result.Status);
            Assert.Equal(EveOrdinaryChargeFailureKind.Capability, result.Failure!.Category);
            Assert.Equal("ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", result.Failure.Code);
            Assert.Equal("Loaded pair is outside ordinary charge capability.", result.Failure.Message);
            Assert.Equal(barrier, result.Failure.Barrier);
            Assert.Null(result.Failure.Attempt);
            Assert.Null(result.Failure.Details); Assert.Null(result.Failure.Issues);
            Assert.Empty(result.CompletedPairs); Assert.Empty(result.Attempts); Assert.Empty(result.ValidatedInputs);
        }
    }
}
