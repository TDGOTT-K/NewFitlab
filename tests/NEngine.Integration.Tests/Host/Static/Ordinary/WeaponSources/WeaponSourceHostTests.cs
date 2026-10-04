using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary.Charge;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.WeaponSources;

public sealed class WeaponSourceHostTests
{
    public static IEnumerable<object[]> Cases => WeaponCases.All.SelectMany(c =>
        new[] { false, true }.Select(explain => new object[] { c.Id, explain }));
    public static IEnumerable<object[]> Layers => new[] { EveOrdinaryEffectFailure.State,
        EveOrdinaryEffectFailure.Skill, EveOrdinaryEffectFailure.Installation, EveOrdinaryEffectFailure.Hull }
        .SelectMany(layer => new[] { false, true }.Select(explain => new object[] { layer, explain }));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Both_entries_consume_accepted_eight_and_reject_before_any_query_or_application(string id, bool explain)
    {
        var c = WeaponCases.All.Single(c => c.Id == id);
        var changes = new JsonArray(); var files = WeaponCases.Files(c, changes); var bytes = WeaponCases.Input(c);
        using var fixture = new WeaponFixture(files, bytes);
        var expected = ChargeAssertions.Read("WeaponSourceReference", id + ".json");
        var service = new EveNativeStaticService(fixture.Data);
        var host = ChargeHostAssertions.Run(service, bytes, explain,
            c.Attribute == 0 ? [new("ship", 49)] : null!);
        var result = ChargeHostAssertions.Owned(host, service);
        WeaponValidationAssertions.Frozen(expected, fixture, bytes, changes, result, id);
        if (c.Attribute != 0)
        {
            Assert.Equal(EveNativeStaticState.ChargeRejected, host.State);
            ChargeHostAssertions.Stopped(host); Assert.Empty(result.CompletedPairs);
        }
        else
        {
            Assert.Equal(EveNativeStaticState.Evaluated, host.State);
            Assert.True(host.Application!.Succeeded); Assert.True(host.Qualification!.PermitsUserReads);
            Assert.Equal(StaticQueryStatus.Success, Assert.Single(host.Evaluation!.Results).Status);
            Assert.Equal(c.Caracal ? 5 : 3, result.CompletedPairs.Count);
            Assert.Same(result.Plan, host.Application.Plan!.InstancePlan);
        }
    }

    [Theory]
    [MemberData(nameof(Layers))]
    public void Structure_precedes_sources_and_each_original_application_layer_follows(
        EveOrdinaryEffectFailure layer, bool explain)
    {
        var c = WeaponCases.All.Single(c => c.Id == "rifter-cycle-zero");
        var files = WeaponCases.Files(c, []);
        if (layer == EveOrdinaryEffectFailure.Hull) BadHull(files);
        files.Seal(); var service = new EveNativeStaticService(files.Admit());
        var request = JsonNode.Parse(WeaponCases.Input(c))!.AsObject();
        var first = request["items"]![0]!;
        first["online"] = false; first["active"] = true;
        var structure = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        Assert.Equal(EveNativeStaticState.InstanceRejected, structure.State); Assert.Null(structure.Charge);
        ChargeHostAssertions.Stopped(structure);
        first["online"] = true; first["active"] = false;
        if (layer == EveOrdinaryEffectFailure.State)
            request["items"]!.AsArray().Single(i => i!["id"]!.GetValue<string>() == "gyro1")!["active"] = true;
        if (layer == EveOrdinaryEffectFailure.Skill) request["skills"] = new JsonObject();
        if (layer == EveOrdinaryEffectFailure.Installation)
            request["items"]![1]!["slotIndex"] = first["slotIndex"]!.DeepClone();
        var sources = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        Assert.Equal(EveNativeStaticState.ChargeRejected, sources.State);
        var result = ChargeHostAssertions.Owned(sources, service);
        Assert.Equal("EVE_CYCLE", result.Failure!.Code);
        if (layer == EveOrdinaryEffectFailure.Skill) Assert.NotEmpty(result.Plan.Diagnostics);
        WeaponValidationAssertions.Owned(result, [604, 128, 128, 51]);
        ChargeHostAssertions.Stopped(sources);
        // The same input without the source failure reaches the original application rejection.
        var validFiles = new EveStaticData.StaticDataFixture();
        if (layer == EveOrdinaryEffectFailure.Hull) BadHull(validFiles);
        validFiles.Seal(); var valid = new EveNativeStaticService(validFiles.Admit());
        var later = ChargeHostAssertions.Run(valid, InstanceFixture.Bytes(request), explain, null!);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, later.State);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, later.Charge!.Status);
        Assert.NotNull(later.Application); Assert.Null(later.Planning); Assert.Null(later.Graph);
        Assert.Equal(layer, later.Application.Error!.Category);

        static void BadHull(EveStaticData.StaticDataFixture files)
            => ChargeControls.Edit(files, [], "typeDogma", 520, row => row["dogmaAttributes"]!.AsArray().Add(
                new JsonObject { ["attributeID"] = 1302, ["value"] = 621 }));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Later_source_rejection_retains_complete_first_pair_without_reaching_application(bool explain)
    {
        var files = WeaponSourceFixture.Create(); WeaponSourceFixture.Complete(files, 21, 31, false);
        WeaponSourceFixture.Value(files, 21, 51, 0); files.Seal();
        var request = InstanceFixture.BasicRequest();
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "second", ["typeId"] = 21,
            ["chargeTypeId"] = 31 });
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "third", ["typeId"] = 20,
            ["chargeTypeId"] = 30 });
        var service = new EveNativeStaticService(files.Admit());
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        var result = ChargeHostAssertions.Owned(host, service);
        WeaponValidationAssertions.Owned(result, WeaponValidationAssertions.Turret, [604, 51]);
        Assert.Equal(EveNativeStaticState.ChargeRejected, host.State); ChargeHostAssertions.Stopped(host);
        Assert.Single(result.CompletedPairs); Assert.Equal("EVE_CYCLE", result.Failure!.Code);
        Assert.Equal(1, result.Failure.Pair.PairIndex); Assert.Equal(1, result.Failure.Pair.ModuleIndex);
        Assert.Equal(result.Attempts.Count, result.ValidatedInputs.Count);
        Assert.Same(result.Attempts[^1], result.Failure.Attempt);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Successful_source_result_is_closed_and_survives_interleaved_failures(bool explain)
    {
        var service = new EveNativeStaticService(new EveStaticData.StaticDataFixture().Admit());
        var bytes = WeaponCases.Input(WeaponCases.All[0]);
        var request = JsonNode.Parse(bytes)!.AsObject();
        var roots = new List<StaticAttributeQuery> { new("ship", 49), new("ship", 48) };
        var first = ChargeHostAssertions.Run(service, bytes, explain, roots);
        var check = ChargeHostAssertions.Owned(first, service);
        WeaponValidationAssertions.Owned(check, WeaponValidationAssertions.Turret,
            WeaponValidationAssertions.Turret, WeaponValidationAssertions.Turret);
        var saved = ChargeAssertions.Json(new { check.CompletedPairs, check.Attempts, check.ValidatedInputs });
        var original = roots.ToArray(); roots.Clear(); Array.Fill(bytes, (byte)0);
        request["items"]![0]!["chargeTypeId"] = 209;
        var rejected = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        Assert.Equal(EveNativeStaticState.ChargeRejected, rejected.State); ChargeHostAssertions.Stopped(rejected);
        var repeated = ChargeHostAssertions.Run(service, WeaponCases.Input(WeaponCases.All[0]), explain, original);
        Assert.Equal(EveNativeStaticState.Evaluated, repeated.State);
        Assert.NotSame(check, repeated.Charge); Assert.NotSame(check.Plan, repeated.Charge!.Plan);
        Assert.NotSame(check.Attempts, repeated.Charge.Attempts);
        ChargeAssertions.Equal(saved, ChargeAssertions.Json(new
            { check.CompletedPairs, check.Attempts, check.ValidatedInputs }));
        ServiceAssertions.Evaluation(first.Evaluation!, repeated.Evaluation!);
    }
}
