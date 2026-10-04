using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;

public sealed class WeaponSourceValidationTests
{
    public static TheoryData<string> Cases => new(WeaponCases.All.Select(c => c.Id));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Accepted_eight_references_keep_failure_bits_full_sources_and_actual_prefix(string id)
    {
        var c = WeaponCases.All.Single(c => c.Id == id);
        var changes = new JsonArray(); var files = WeaponCases.Files(c, changes); var input = WeaponCases.Input(c);
        using var fixture = new WeaponFixture(files, input);
        var expected = ChargeAssertions.Read("WeaponSourceReference", id + ".json");
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(fixture.Plan);
        Assert.Same(fixture.Plan, result.Plan);
        WeaponValidationAssertions.Frozen(expected, fixture, input, changes, result, id);
        Assert.Equal(c.Caracal ? 501 : 484, fixture.Plan.Instances[2].TypeId);
        Assert.Equal(c.Caracal ? 209 : 178, fixture.Plan.Instances[3].TypeId);
        Assert.Equal(c.Attribute == 0 ? (c.Caracal ? 5 : 3) : 0, result.CompletedPairs.Count);
        if (c.Attribute != 0)
        {
            Assert.Equal(c.Unit ? EveOrdinaryChargeFailureKind.Unit : EveOrdinaryChargeFailureKind.Value,
                result.Failure!.Category);
            Assert.Equal(c.Unit || c.Type is 484 or 501 ? 2 : 3, result.Failure.Attempt!.InstanceIndex);
            Assert.Equal(c.Attribute, result.Failure.Attempt.AttributeId);
            Assert.Equal(c.Attribute == 51 && c.Value == 0 ? result.Attempts.Count : result.Attempts.Count - 1,
                result.ValidatedInputs.Count);
        }
        var old = EveOrdinaryChargeValidation.Validate(fixture.Plan);
        Assert.Same(fixture.Plan, old.Plan);
        Assert.Equal(EveOrdinaryChargeScope.RawConventionalWeaponChargePair, old.Scope);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, old.Status);
        Assert.Equal(c.Caracal ? 5 : 3, old.CompletedPairs.Count);
        Assert.Equal(c.Caracal ? Enumerable.Repeat(new[] { 604, 605 }, 5).SelectMany(a => a)
            : Enumerable.Repeat(new[] { 604, 128, 128 }, 3).SelectMany(a => a),
            old.Attempts.Select(a => a.AttributeId));
        Assert.Equal(old.Attempts.Count, old.ValidatedInputs.Count);
    }

    [Fact]
    public void Accepted_identity_keeps_original_requests_files_core_pdb_locks_and_source_windows()
    {
        HullCapture.CheckOriginals();
        HullJson.Equal(ChargeAssertions.Read("WeaponSourceReference", "identity.json"),
            JsonSerializer.SerializeToNode(WeaponCapture.Identity(), CalibrationCapture.Options), "identity");
        Assert.Equal(0, (int)EveOrdinaryChargeScope.RawConventionalWeaponChargePair);
        Assert.Equal(1, (int)EveOrdinaryChargeScope.RawConventionalWeaponChargePairAndWeaponSources);
    }
}
