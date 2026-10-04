using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeValidation;

public sealed class ChargeStructureTests
{
    [Theory]
    [InlineData(512, 30, 0, EveOrdinaryChargeBarrier.Defender)]
    [InlineData(20, 88, 0, EveOrdinaryChargeBarrier.Defender)]
    [InlineData(20, 30, 6422, EveOrdinaryChargeBarrier.Disruption)]
    [InlineData(20, 30, 6423, EveOrdinaryChargeBarrier.Disruption)]
    [InlineData(20, 30, 6424, EveOrdinaryChargeBarrier.Disruption)]
    [InlineData(20, 30, 6427, EveOrdinaryChargeBarrier.Sensor)]
    [InlineData(20, 30, 2670, EveOrdinaryChargeBarrier.Sensor)]
    [InlineData(20, 30, 4559, EveOrdinaryChargeBarrier.Tracking)]
    [InlineData(20, 30, 6135, EveOrdinaryChargeBarrier.Tracking)]
    [InlineData(20, 30, 6557, EveOrdinaryChargeBarrier.Tracking)]
    [InlineData(20, 30, 6428, EveOrdinaryChargeBarrier.Tracking)]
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
    public void Each_special_barrier_is_capability_only_with_no_raw_reads(int module, int charge, int effect,
        EveOrdinaryChargeBarrier barrier)
    {
        var files = ChargeStructureFixture.Files(module, charge, extra: effect == 0 ? [] : [effect]);
        files.Seal();
        var plan = new InstanceFixture().Plan(InstanceFixture.Bytes(InstanceFixture.BasicRequest()), files.Admit());
        var result = EveOrdinaryChargeValidation.Validate(plan);
        Unsupported(result, barrier); Assert.Empty(result.CompletedPairs);
        Assert.Empty(result.Attempts); Assert.Empty(result.ValidatedInputs);
        ChargeAssertions.Pending(plan);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(6995)]
    [InlineData(8037)]
    [InlineData(9000)]
    [InlineData(-1)]
    public void Missing_unknown_special_and_multiple_defaults_never_read_pair_attributes(int id)
    {
        var defaults = id == 0 ? Array.Empty<int>() : id == -1 ? new[] { 34, 101 } : new[] { id };
        var files = ChargeStructureFixture.Files(defaults: defaults); files.Seal();
        var plan = new InstanceFixture().Plan(InstanceFixture.Bytes(InstanceFixture.BasicRequest()), files.Admit());
        var result = EveOrdinaryChargeValidation.Validate(plan);
        Unsupported(result, EveOrdinaryChargeBarrier.DefaultEffect);
        Assert.Empty(result.Attempts); Assert.Empty(result.ValidatedInputs); Assert.Empty(result.CompletedPairs);
    }

    [Fact]
    public void No_charge_does_not_classify_or_read_unknown_module()
    {
        var files = ChargeStructureFixture.Files(defaults: [9000]); files.Seal();
        var request = InstanceFixture.BasicRequest(); request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var plan = new InstanceFixture().Plan(InstanceFixture.Bytes(request), files.Admit());
        var result = EveOrdinaryChargeValidation.Validate(plan);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, result.Status);
        Assert.Empty(result.Attempts); Assert.Empty(result.ValidatedInputs); Assert.Empty(result.CompletedPairs);
        ChargeAssertions.Pending(plan);
    }

    [Theory]
    [InlineData(34, EveOrdinaryChargeFamily.ConventionalTurret)]
    [InlineData(101, EveOrdinaryChargeFamily.Missile)]
    public void Non_sample_types_use_family_not_effect_category_and_keep_owned_objects(int effect,
        EveOrdinaryChargeFamily family)
    {
        var files = ChargeStructureFixture.Files(defaults: [effect]);
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryChargeValidation.Validate(fixture.Plan);
        var completed = Assert.Single(result.CompletedPairs);
        Assert.Equal(family, completed.Family); Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, result.Status);
        Assert.Equal(effect == 34 ? new[] { 604, 128, 128 } : new[] { 604 },
            result.Attempts.Select(a => a.AttributeId));
        foreach (var a in result.Attempts)
        {
            // Public frozen raw reads, not an invented numeric expectation or full Analyze qualification.
            var raw = fixture.Store.Attribute(a.Instance.TypeId, a.AttributeId);
            Assert.Equal(BitConverter.DoubleToInt64Bits(raw.Value),
                BitConverter.DoubleToInt64Bits(a.Raw.Value!.Value));
            Assert.Equal(raw.UnitId, a.Raw.UnitId);
            Assert.Same(fixture.Plan.Data.Attributes.Single(d => d.Record.Id == a.AttributeId), a.Definition);
            Assert.Same(fixture.Plan.Instances[a.InstanceIndex], a.Instance);
            Assert.Same(a.Instance.Attributes[a.AttributeId].Source, a.Raw.Source);
        }
        Assert.Same(fixture.Plan, result.Plan);
        Assert.Same(fixture.Plan.Instances[2], completed.Pair.Module);
        Assert.Same(fixture.Plan.Instances[3], completed.Pair.Charge);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<EveOrdinaryChargeCompletedPair>)result.CompletedPairs).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveOrdinaryChargeAttempt>)result.Attempts).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveOrdinaryChargeAttempt>)result.ValidatedInputs).Clear());
        ChargeAssertions.Pending(fixture.Plan);
    }

    [Fact]
    public void Later_unknown_preserves_completed_pair_and_read_prefix_without_complete_success()
    {
        var files = ChargeStructureFixture.Files(defaults: [9000]); files.Seal();
        var request = InstanceFixture.BasicRequest();
        request["items"]!.AsArray().Insert(0, new JsonObject
            { ["id"] = "first", ["typeId"] = 21, ["chargeTypeId"] = 31 });
        var plan = new InstanceFixture().Plan(InstanceFixture.Bytes(request), files.Admit());
        var result = EveOrdinaryChargeValidation.Validate(plan);
        Unsupported(result, EveOrdinaryChargeBarrier.DefaultEffect);
        Assert.Equal("module.first", Assert.Single(result.CompletedPairs).Pair.Module.Id);
        Assert.Equal("module.first", Assert.Single(result.Attempts).Instance.Id);
        Assert.Same(result.Attempts[0], Assert.Single(result.ValidatedInputs));
        Assert.Equal(1, result.Failure!.Pair.PairIndex); Assert.Equal(1, result.Failure.Pair.ModuleIndex);
        ChargeAssertions.Pending(plan);
    }

    [Fact]
    public void Missing_definition_matches_public_Sde_exception_details_and_null_raw_value()
    {
        using var fixture = new EffectFixture(ChargeStructureFixture.Files(missingSizeDefinition: true),
            InstanceFixture.BasicRequest());
        var old = Assert.Throws<EngineException>(() => fixture.Store.Attribute(20, 128));
        var result = EveOrdinaryChargeValidation.Validate(fixture.Plan);
        ChargeAssertions.Failure(ChargeAssertions.Json(new { old.Code, old.Message, old.Details, old.Issues }), result);
        Assert.Equal(new[] { 604, 128 }, result.Attempts.Select(a => a.AttributeId));
        Assert.Single(result.ValidatedInputs); Assert.Empty(result.CompletedPairs);
        var failed = result.Attempts[^1]; Assert.Same(failed, result.Failure!.Attempt);
        Assert.Equal(EveAttributeValueStatus.AttributeMissing, failed.Raw.Status);
        Assert.Null(failed.Definition); Assert.Null(failed.Raw.Source); Assert.Null(failed.Raw.Value);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)result.Failure.Details!.Dependencies!).Clear());
    }

    [Theory]
    [InlineData(512, EveOrdinaryChargeBarrier.Defender)]
    [InlineData(1699, EveOrdinaryChargeBarrier.Disruption)]
    public void Earlier_special_route_wins_over_later_routes(int group, EveOrdinaryChargeBarrier barrier)
    {
        var files = ChargeStructureFixture.Files(group, 4808, extra: [6422, 6427, 4559]); files.Seal();
        var plan = new InstanceFixture().Plan(InstanceFixture.Bytes(InstanceFixture.BasicRequest()), files.Admit());
        var result = EveOrdinaryChargeValidation.Validate(plan);
        Unsupported(result, barrier); Assert.Empty(result.Attempts);
    }

    private static void Unsupported(EveOrdinaryChargeResult result, EveOrdinaryChargeBarrier barrier)
    {
        Assert.Equal(EveOrdinaryChargeStatus.Unsupported, result.Status);
        Assert.Equal(EveOrdinaryChargeFailureKind.Capability, result.Failure!.Category);
        Assert.Equal("ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", result.Failure.Code);
        Assert.Equal(barrier, result.Failure.Barrier);
        Assert.Null(result.Failure.Attempt); Assert.Null(result.Failure.Details); Assert.Null(result.Failure.Issues);
    }
}
