using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeValidation;

public sealed class ChargeValidationTests
{
    public static IEnumerable<object[]> Cases => ChargeCases.All.Append(ChargeCases.Alternate)
        .Select(c => new object[] { c.Id });
    public static IEnumerable<object[]> Controls => ChargeControls.Ids.Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Original_frozen_controls_and_real_admission_boundary(string id)
    {
        var c = ChargeCases.All.Append(ChargeCases.Alternate).Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = ChargeCases.Files(c, changes); files.Seal();
        var data = files.Compile();
        var request = ChargeCases.Request(c);
        var admission = data.Data is null ? null :
            EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
        var expected = id == ChargeCases.Alternate.Id
            ? ChargeAssertions.Read("ChargeReference", "alternate.json")["Actual"]!
            : ChargeAssertions.Read("ChargeReference", "expected.json")[id]!;
        if (id == "explicit-last-group")
        {
            Assert.Null(data.Data); Assert.Null(admission);
            ChargeAssertions.Equal(expected["T113Failure"], ChargeAssertions.Json(data.Error!));
            return;
        }
        Assert.Null(data.Error); Assert.Null(admission!.Error);
        var plan = Assert.IsType<EveFitInstancePlan>(admission.Plan);
        var result = EveOrdinaryChargeValidation.Validate(plan);
        Assert.Same(plan, result.Plan);
        Assert.Equal(EveOrdinaryChargeScope.RawConventionalWeaponChargePair, result.Scope);
        ChargeAssertions.Failure(id == "cpu-alone" ? null : expected["AnalyzeFailure"], result);
        ChargeAssertions.Sources(expected["PairSources"]!, result);
        ChargeAssertions.Pending(plan);
        var success = id is "rifter-original" or "caracal-original" or "explicit-second-group" or "cpu-alone";
        Assert.Equal(success ? expected["PairSources"]!.AsArray().Count : 0, result.CompletedPairs.Count);
        if (success)
        {
            var group = id == "explicit-second-group" ? 605 : 604;
            var perPair = c.Caracal ? new[] { 604, 605 } : new[] { group, 128, 128 };
            Assert.Equal(Enumerable.Repeat(perPair, result.CompletedPairs.Count).SelectMany(a => a),
                result.Attempts.Select(a => a.AttributeId));
            Assert.Equal(result.Attempts.Count, result.ValidatedInputs.Count);
        }
        else
        {
            var ids = id == "group-missing" ? Array.Empty<int>() : id == "size-mismatch"
                ? new[] { 604, 128, 128 } : c.Caracal ? new[] { 604, 605 } : new[] { 604 };
            Assert.Equal(ids, result.Attempts.Select(a => a.AttributeId));
            Assert.Equal(id is "group-unit" or "group-negative" ? 0 : ids.Length, result.ValidatedInputs.Count);
        }
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void Public_combination_faults_match_frozen_fields_bits_sources_and_order(string id)
    {
        var c = ChargeControls.Create(id);
        using var fixture = new EffectFixture(c.Files, c.Request);
        var expected = ChargeAssertions.Read("ChargeValidation", "expected.json")[id]!;
        var control = ChargeAssertions.Json(ChargeCapture.Control(new(id), c.Files, c.Request, c.Changes,
            null, null, fixture.Plan)).AsObject();
        control.Remove("Files");
        ChargeAssertions.Equal(expected["Control"], control);
        var actual = ChargeCapture.Observe(fixture, c.Request, out var full);
        ChargeAssertions.Equal(expected["Actual"], actual);
        ChargeAssertions.Equal(actual["AnalyzeFailure"], JsonNode.Parse(full)!["AnalyzeFailure"]);
        var result = EveOrdinaryChargeValidation.Validate(fixture.Plan);
        ChargeAssertions.Failure(actual["AnalyzeFailure"], result);
        ChargeAssertions.Sources(actual["PairSources"]!, result);
        ChargeAssertions.Pending(fixture.Plan);
        if (id is "signed-zero-size" or "fractional-size")
        {
            Assert.Equal(actual["PairSources"]!.AsArray().Count, result.CompletedPairs.Count);
            Assert.Equal(result.Attempts.Count, result.ValidatedInputs.Count);
            return;
        }
        var order = id switch
        {
            "matched-604-bad-605" => new[] { 604, 605 },
            "group-before-size" or "fractional-group" => [604],
            "second-pair-cross" => [604, 128, 128, 604],
            "charge-size-missing" => [604, 128, 128],
            _ => [604, 128],
        };
        Assert.Equal(order, result.Attempts.Select(a => a.AttributeId));
        Assert.Equal(id == "second-pair-cross" ? 1 : 0, result.CompletedPairs.Count);
        var invalidRead = id is not ("second-pair-cross" or "fractional-group");
        Assert.Equal(order.Length - (invalidRead ? 1 : 0), result.ValidatedInputs.Count);
        if (invalidRead) Assert.Same(result.Attempts[^1], result.Failure!.Attempt);
        if (id == "second-pair-cross")
        {
            Assert.Equal(1, result.Failure!.Pair.PairIndex); Assert.Equal(1, result.Failure.Pair.ModuleIndex);
            Assert.Equal(4, result.Failure.Pair.ModuleInstanceIndex);
            Assert.Equal(5, result.Failure.Pair.ChargeInstanceIndex);
        }
    }
}
