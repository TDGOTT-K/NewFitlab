using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeHostReference;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using NEngine.Integration.Tests.Host.Static.Ordinary.Installation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Charge;

public sealed class ChargeHostTests
{
    public static IEnumerable<object[]> Combinations => HostCases.All
        .SelectMany(c => new[] { false, true }.Select(explain => new object[] { c.Id, explain }));
    public static IEnumerable<object[]> OriginalPairs => ChargeCases.All.Where(c => c.Id != "explicit-last-group")
        .Append(ChargeCases.Alternate)
        .SelectMany(c => new[] { false, true }.Select(explain => new object[] { c.Id, explain }));

    [Theory]
    [MemberData(nameof(Combinations))]
    public void Frozen_combinations_preserve_boundary_pair_order_and_diagnostics(string id, bool explain)
    {
        var c = HostCases.All.Single(c => c.Id == id);
        var files = HostCases.Files(c, []);
        var request = HostCases.Request(c);
        var service = new EveNativeStaticService(files.Admit());
        var frozen = ChargeAssertions.Read("ChargeHostReference", "expected.json")[id]!;
        var control = ChargeAssertions.Read("ChargeHostReference", "controls.json")[id]!;
        var bytes = InstanceFixture.Bytes(request);
        Assert.Equal(control["InputSha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
        Assert.Equal(control["DerivedManifestSha256"]!.GetValue<string>(),
            StaticDataFixture.Hash(files.ManifestBytes));
        // Invalid user queries make every early return prove that no graph or numeric phase was reached.
        var early = c.Independent || id is not ("no-charge" or "offline-legal");
        var host = ChargeHostAssertions.Run(service, bytes, explain, early ? null! : [new("ship", 49)]);
        if (c.Independent)
        {
            Assert.Equal(EveNativeStaticState.InstanceRejected, host.State);
            Assert.Null(host.Instances.Plan); Assert.Null(host.Charge);
            ChargeAssertions.Equal(frozen["T114Failure"], ChargeAssertions.Json(host.Instances.Error!));
            ChargeHostAssertions.Stopped(host);
            // The independent old observation differs for the last two controls; do not copy its priority.
            Assert.Equal(id == "structure-before-bad" ? "EVE_ITEM_STATE" : "EVE_CHARGE_INCOMPATIBLE",
                frozen["AnalyzeFailure"]!["Code"]!.GetValue<string>());
            return;
        }
        var check = ChargeHostAssertions.Owned(host, service);
        Assert.Equal(control["SourceManifestSha256"]!.GetValue<string>(), check.Plan.SourceManifestSha256);
        ChargeAssertions.Failure(frozen["AnalyzeFailure"], check);
        WeaponSources.WeaponSourceHostAssertions.Sources(frozen["PairSources"]!, check,
            id == "no-charge" ? [] : frozen["AnalyzeFailure"] is not null
                ? [id == "two-bad-reverse" ? [604, 128, 128] : [604]]
                : Enumerable.Repeat(NativeFitting.WeaponSourceValidation.WeaponValidationAssertions.Turret, 3)
                    .ToArray());
        if (frozen["AnalyzeFailure"] is not null)
        {
            Assert.Equal(EveNativeStaticState.ChargeRejected, host.State);
            ChargeHostAssertions.Stopped(host);
            Assert.Empty(check.CompletedPairs);
            Assert.Equal(id == "two-bad-reverse" ? new[] { 604, 128, 128 } : new[] { 604 },
                check.Attempts.Select(a => a.AttributeId));
            Assert.Equal(check.Attempts.Count, check.ValidatedInputs.Count);
            Assert.Equal(id == "two-bad-reverse" ? "module.gun2" : "module.gun1", check.Failure!.Pair.Module.Id);
            Assert.Equal(0, check.Failure.Pair.PairIndex);
            Assert.Equal(id == "gyro-before-bad" ? 1 : 0, check.Failure.Pair.ModuleIndex);
            return;
        }
        if (id == "no-charge")
        {
            Assert.Empty(check.CompletedPairs); Assert.Empty(check.Attempts); Assert.Empty(check.ValidatedInputs);
        }
        else
        {
            Assert.Equal(3, check.CompletedPairs.Count);
            Assert.Equal(Enumerable.Repeat(new[] { 604, 128, 128, 51, 64, 114, 116, 117, 118 }, 3)
                .SelectMany(v => v),
                check.Attempts.Select(a => a.AttributeId));
            Assert.Equal(27, check.ValidatedInputs.Count);
        }
        if (id is "same-state-legal" or "occupied-legal")
        {
            Assert.Equal(EveNativeStaticState.ApplicationRejected, host.State);
            var application = host.Application!;
            Assert.Null(application.Plan); Assert.Null(host.Graph); Assert.Null(host.Planning);
            Assert.Null(host.Evaluation); Assert.Null(host.Explanation); Assert.Null(host.Qualification);
            var diagnostics = id == "same-state-legal"
                ? ChargeAssertions.Json(application.StateDiagnostics.Select(d =>
                    new { d.Code, d.Message, d.InstanceId, d.Details }))
                : ChargeAssertions.Json(application.InstallationValidation!.Diagnostics.Select(d =>
                    new { d.Code, d.Message, d.InstanceId, d.Details }));
            ChargeAssertions.Equal(frozen["Analysis"]!["Errors"], diagnostics);
            Assert.Equal(id == "same-state-legal" ? EveOrdinaryEffectFailure.State
                : EveOrdinaryEffectFailure.Installation, application.Error!.Category);
            InstallationHostAssertions.Origins(application.InstallationValidation!);
            OrdinaryAssertions.Coverage(check.Plan, application);
        }
        else
        {
            Assert.Equal(EveNativeStaticState.Evaluated, host.State);
            Assert.True(host.Qualification!.PermitsUserReads);
            Assert.Equal(StaticQueryStatus.Success, Assert.Single(host.Evaluation!.Results).Status);
        }
    }

    [Theory]
    [MemberData(nameof(OriginalPairs))]
    public void Both_entries_keep_pair_failure_fields_and_success_before_cpu_fault(string id, bool explain)
    {
        var c = ChargeCases.All.Append(ChargeCases.Alternate).Single(c => c.Id == id);
        var files = ChargeCases.Files(c, []); files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        var frozen = id == ChargeCases.Alternate.Id
            ? ChargeAssertions.Read("ChargeReference", "alternate.json")["Actual"]!
            : ChargeAssertions.Read("ChargeReference", "expected.json")[id]!;
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(ChargeCases.Request(c)), explain,
            [new("ship", 49)]);
        var check = ChargeHostAssertions.Owned(host, service);
        ChargeAssertions.Failure(id == "cpu-alone" ? null : frozen["AnalyzeFailure"], check);
        WeaponSources.WeaponSourceHostAssertions.Sources(frozen["PairSources"]!, check,
            WeaponSources.WeaponSourceHostAssertions.OriginalOrder(id, c.Caracal));
        if (check.Status == EveOrdinaryChargeStatus.Rejected)
        {
            Assert.Equal(EveNativeStaticState.ChargeRejected, host.State); ChargeHostAssertions.Stopped(host);
        }
        else if (id == "cpu-alone")
        {
            Assert.Equal(EveNativeStaticState.QualificationRejected, host.State);
            Assert.Equal(frozen["AnalyzeFailure"]!["Code"]!.GetValue<string>(), host.Qualification!.Failure!.Code);
            Assert.Equal(3, check.CompletedPairs.Count);
            Assert.Empty(host.Evaluation!.CompletedRootIndices);
            if (explain) Assert.Empty(host.Explanation!.Reads);
        }
        else Assert.Equal(EveNativeStaticState.Evaluated, host.State);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Legal_gyro_twin_keeps_both_declared_states_and_complete_public_diagnostics(bool before, bool explain)
    {
        var c = new HostCase(before ? "gyro-before-bad" : "gyro-after-bad");
        var files = HostCases.Files(c, []);
        var request = HostCases.Request(c);
        request["items"]!.AsArray().Single(i => i!["id"]!.GetValue<string>() == "gun1")!["chargeTypeId"] = 178;
        using var fixture = new EffectFixture(files, request);
        // The old public entry supplies this legal twin's expectation, never the new Host result.
        var expected = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        Assert.Empty(expected.Warnings); Assert.True(expected.StaticCoverageComplete);
        var service = new EveNativeStaticService(fixture.Data);
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        var check = ChargeHostAssertions.Owned(host, service);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, check.Status);
        Assert.Equal(3, check.CompletedPairs.Count);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, host.State);
        Assert.Equal(EveOrdinaryEffectFailure.State, host.Application!.Error!.Category);
        StateAssertions.Issues(expected.Errors, host.Application.StateDiagnostics);
        StateAssertions.Origins(check.Plan, host.Application.StateDiagnostics);
        var gyro = check.Plan.DeclaredStates.Single(s => s.InstanceId == "module.gyro1");
        Assert.True(gyro.Active);
        Assert.True(check.Plan.Instances.Single(i => i.Id == gyro.InstanceId).Overheated);
        Assert.Null(host.Application.Plan); Assert.Null(host.Planning); Assert.Null(host.Graph);
        Assert.Null(host.Qualification); Assert.Null(host.Evaluation); Assert.Null(host.Explanation);
    }
}
