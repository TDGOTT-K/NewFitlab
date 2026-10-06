using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Charge;
using NEngine.Integration.Tests.Host.Static.Ordinary.Installation;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.SkillHostReference;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Skills;

public sealed class SkillHostTests
{
    public static IEnumerable<object[]> Singles => SkillCases.All.SelectMany(id =>
        new[] { false, true }.Select(explain => new object[] { id, explain }));
    public static IEnumerable<object[]> Combinations => SkillHostCases.All.SelectMany(c =>
        new[] { false, true }.Select(explain => new object[] { c.Id, explain }));

    [Theory]
    [MemberData(nameof(Singles))]
    public void Both_entries_project_all_six_frozen_skill_controls_in_original_order(string id, bool explain)
    {
        var files = new StaticDataFixture();
        var service = new EveNativeStaticService(files.Admit());
        var request = SkillCases.Request(id); var expected = SkillJson.Read(id + ".json");
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain,
            id == "original" ? [new("ship", 37)] : null!);
        var check = ChargeHostAssertions.Owned(host, service);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, check.Status);
        var application = Assert.IsType<EveOrdinaryEffectResult>(host.Application);
        SkillHostAssertions.Projection(check.Plan, application, expected["Actual"]!["Analysis"]!["Errors"]);
        SkillSourceAssertions.Verify(check.Plan, files, request); SkillHostSources.Verify(check.Plan, files);
        SkillJson.Equal(expected["Sources"], SkillReferenceTests.Node(SkillSources.Project(check.Plan)));
        if (id == "original")
        {
            Assert.Equal(EveNativeStaticState.Evaluated, host.State); Assert.Empty(application.SkillDiagnostics);
            OrdinaryAssertions.Identity(host.Instances, application, host.Graph!.Query!);
            if (explain) OrdinaryAssertions.Explanation(host.Explanation!);
        }
        else
        {
            Assert.Equal(EveNativeStaticState.ApplicationRejected, host.State); Rejected(host);
            SkillError(check.Plan, application);
            Assert.Empty(application.StateDiagnostics); Assert.Empty(application.InstallationValidation!.Diagnostics);
            Assert.Null(expected["Actual"]!["AnalyzeFailure"]);
            Assert.Equal("EVE_COMPILE_COVERAGE", expected["Compile"]!["Failure"]!["Code"]!.GetValue<string>());
            Assert.False(expected["Compile"]!["SnapshotPresent"]!.GetValue<bool>());
        }
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void Both_entries_keep_structure_charge_state_skill_and_installation_boundaries(string id, bool explain)
    {
        var c = SkillHostCases.All.Single(c => c.Id == id); var changes = new JsonArray();
        var files = SkillHostCases.Files(c, changes); var request = SkillHostCases.Request(c);
        var service = new EveNativeStaticService(files.Admit());
        var expected = SkillHostReferenceTests.Read(id + ".json");
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        if (c.Independent)
        {
            Assert.Equal(EveNativeStaticState.InstanceRejected, host.State);
            SkillJson.Equal(expected["Admission"]!["T114Failure"], SkillReferenceTests.Node(host.Instances.Error!));
            Assert.Null(host.Instances.Plan); Assert.Null(host.Charge); ChargeHostAssertions.Stopped(host);
            Assert.Null(expected["Sources"]); Assert.Null(expected["Actual"]!["PairSources"]);
            return;
        }
        var check = ChargeHostAssertions.Owned(host, service);
        Assert.NotEmpty(check.Plan.Diagnostics);
        SkillSourceAssertions.Verify(check.Plan, files, request); SkillHostSources.Verify(check.Plan, files);
        SkillJson.Equal(expected["Sources"], SkillHostCapture.Node(SkillHostSources.Project(check.Plan)));
        if (id is "skill-bad-pair" or "skill-unsupported-pair")
        {
            Assert.Equal(EveNativeStaticState.ChargeRejected, host.State); ChargeHostAssertions.Stopped(host);
            Assert.Equal(id == "skill-bad-pair" ? EveOrdinaryChargeStatus.Rejected
                : EveOrdinaryChargeStatus.Unsupported, check.Status);
            if (id == "skill-bad-pair") ChargeAssertions.Failure(expected["Actual"]!["AnalyzeFailure"], check);
            else
            {
                Assert.Equal("EVE_WEAPON_UNSUPPORTED",
                    expected["Actual"]!["AnalyzeFailure"]!["Code"]!.GetValue<string>());
                Assert.NotEqual("EVE_WEAPON_UNSUPPORTED", check.Failure!.Code);
                Assert.Equal("ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", check.Failure.Code);
            }
            ChargeAssertions.Sources(expected["Actual"]!["PairSources"]!, check);
            return;
        }
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, check.Status);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, host.State); Rejected(host);
        var app = host.Application!; var errors = expected["Actual"]!["Analysis"]!["Errors"]!;
        SkillHostAssertions.Projection(check.Plan, app, errors);
        SkillJson.Equal(Filter(errors, "MODULE_"), SkillReferenceTests.Node(app.StateDiagnostics.Select(d =>
            new { d.Code, d.Message, d.InstanceId, d.Details })));
        SkillJson.Equal(Filter(errors, "SLOT_", "RIG_"),
            SkillReferenceTests.Node(app.InstallationValidation!.Diagnostics.Select(d =>
                new { d.Code, d.Message, d.InstanceId, d.Details })));
        StateAssertions.Origins(check.Plan, app.StateDiagnostics);
        InstallationHostAssertions.Origins(app.InstallationValidation);
        if (id.StartsWith("skill-state-", StringComparison.Ordinal))
        {
            Assert.Equal(EveOrdinaryEffectFailure.State, app.Error!.Category);
            Assert.Equal(app.StateDiagnostics[0].Code, app.Error.Code);
            Assert.Equal($"instances[{app.StateDiagnostics[0].InstanceIndex}]/state", app.Error.Path);
            Assert.Null(app.Error.CoverageIndex); Assert.Equal(2, app.StateDiagnostics.Count);
        }
        else SkillError(check.Plan, app);
        Assert.Equal(id == "skill-offline-rig" ? 5 : 4, app.InstallationValidation.Slots.Count);
        if (id == "skill-declaration")
        {
            var row = Assert.Single(app.Coverage, r => r.SourceId == "module.gyro1" && r.EffectId == 89);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, row.Error!.Category);
            Assert.Equal("DOGMA_OPERATION", row.Error.Code); Assert.Null(row.TargetCount);
        }
        if (id == "skill-adapter")
        {
            SpecializationNoTargets(check.Plan, app);
            // Frozen no-target coverage coexists with the original missing3318 skill refusal.
            Assert.True(expected["Actual"]!["Analysis"]!["StaticCoverageComplete"]!.GetValue<bool>());
            var frozen = Assert.Single(expected["Actual"]!["Analysis"]!["Coverage"]!.AsArray(),
                r => r!["SourceId"]!.GetValue<string>() == "skill.25718"
                    && r["EffectId"]!.GetValue<int>() == 1851)!;
            Assert.Equal("resolved_no_targets", frozen["Status"]!.GetValue<string>());
            Assert.Equal(0, frozen["MatchedTargets"]!.GetValue<int>());
            Assert.Equal("Missile specialization cycle bonus only on modules requiring the specific skill.",
                frozen["Reason"]!.GetValue<string>());
            var refusal = expected["Compile"]!["Failure"]!;
            Assert.Equal("Only admitted, resource-valid fixed fitting graphs can be compiled.",
                refusal["Message"]!.GetValue<string>());
            Assert.Null(refusal["Details"]); Assert.Null(refusal["Issues"]);
        }
        Assert.Equal("EVE_COMPILE_COVERAGE", expected["Compile"]!["Failure"]!["Code"]!.GetValue<string>());
    }

    private static JsonArray Filter(JsonNode errors, params string[] prefixes) => new(errors.AsArray()
        .Where(e => prefixes.Any(p => e!["Code"]!.GetValue<string>().StartsWith(p, StringComparison.Ordinal)))
        .Select(e => e!.DeepClone()).ToArray());

    internal static void SpecializationNoTargets(EveFitInstancePlan plan, EveOrdinaryEffectResult app)
    {
        var skill = Assert.Single(plan.Instances, i => i.Id == "skill.25718");
        Assert.Equal(25718, skill.TypeId); Assert.Equal(16, skill.CategoryId);
        var row = Assert.Single(app.Coverage, r => r.SourceId == skill.Id && r.EffectId == 1851);
        Assert.Equal("selfRof", row.Name); Assert.Equal(0, row.EffectCategoryId);
        Assert.Equal(EveOrdinaryEffectState.ResolvedNoTargets, row.State);
        Assert.Equal(0, row.TargetCount); Assert.Null(row.Error);
        Assert.Same(plan.Data.TypeDogma.Single(d => d.Record.Id == skill.TypeId).Record, row.TypeDogmaSource);
        Assert.Same(plan.Data.Effects.Single(e => e.Record.Id == 1851).Record, row.EffectSource);
        Assert.NotEmpty(row.EffectSource.Sources); Assert.NotEmpty(row.TypeDogmaSource.Sources);
    }

    internal static void SkillError(EveFitInstancePlan plan, EveOrdinaryEffectResult app)
    {
        Assert.Equal(EveOrdinaryEffectFailure.Skill, app.Error!.Category);
        Assert.Equal("SKILL_REQUIRED", app.Error.Code); Assert.Equal(plan.Diagnostics[0].Path, app.Error.Path);
        Assert.Null(app.Error.CoverageIndex); Assert.Null(app.Error.Declaration);
    }

    internal static void Rejected(ChargeHostView host)
    {
        Assert.Null(host.Application!.Plan); Assert.False(host.Application.Succeeded);
        Assert.Null(host.Planning); Assert.Null(host.Graph); Assert.Null(host.Qualification);
        Assert.Null(host.Evaluation); Assert.Null(host.Explanation);
    }
}
