using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Charge;
using NEngine.Integration.Tests.Host.Static.Ordinary.Skills;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.HullHostReference;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.HullValidation;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Hull;

public sealed class HullHostTests
{
    public static IEnumerable<object[]> Singles => HullCases.All.SelectMany(c =>
        new[] { false, true }.Select(explain => new object[] { c.Id, explain }));
    public static IEnumerable<object[]> Mappings => HullMappingCases.All.SelectMany(id =>
        new[] { false, true }.Select(explain => new object[] { id, explain }));
    public static IEnumerable<object[]> Combinations => HullHostCases.All.SelectMany(c =>
        new[] { false, true }.Select(explain => new object[] { c.Id, explain }));

    [Theory]
    [MemberData(nameof(Singles))]
    public void Both_entries_keep_all_eighteen_frozen_hull_projections(string id, bool explain)
    {
        var c = HullCases.All.Single(c => c.Id == id);
        var files = HullCases.Files(c, []); files.Seal();
        var service = new EveNativeStaticService(files.Admit()); var request = HullCases.Request(c);
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain,
            c.Group is null && c.Type is null || id is "group-match" or "type-match" or "renamed-match" or "or-match"
                ? [new("ship", 37)] : null!);
        var app = Assert.IsType<EveOrdinaryEffectResult>(host.Application);
        var hull = Assert.IsType<EveOrdinaryHullResult>(app.HullValidation);
        HullValidationAssertions.Projection(HullValidationAssertions.Read("HullReference", "expected.json")[id]!, hull);
        HullHostAssertions.Identity(host, service, files, request);
        if (hull.Status == EveOrdinaryHullStatus.LimitedComplete)
        {
            Assert.Equal(EveNativeStaticState.Evaluated, host.State);
            Assert.Same(host.Instances.Plan, app.Plan!.InstancePlan);
            OrdinaryAssertions.Identity(host.Instances, app, host.Graph!.Query!);
            if (explain) OrdinaryAssertions.Explanation(host.Explanation!);
        }
        else
        {
            HullHostAssertions.Error(host);
            if (hull.SourceFault is not null) HullHostAssertions.EarlyStop(app);
            else HullHostAssertions.LaterLayers(host);
        }
    }

    [Theory]
    [MemberData(nameof(Mappings))]
    public void Both_entries_read_types_mapping_even_without_type_dogma(string id, bool explain)
    {
        var files = HullMappingCases.Files(id, []); files.Seal();
        var service = new EveNativeStaticService(files.Admit()); var request = HullMappingCases.Request();
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain,
            id == "mapped-match" ? [new("ship", 37)] : null!);
        var app = Assert.IsType<EveOrdinaryEffectResult>(host.Application);
        var hull = Assert.IsType<EveOrdinaryHullResult>(app.HullValidation);
        HullValidationAssertions.Projection(HullValidationAssertions.Read("HullValidation",
            id == "mapped-no-dogma" ? "mapped-mismatch.json" : id + ".json"), hull);
        HullHostAssertions.Identity(host, service, files, request);
        var module = Assert.Single(hull.CheckedModules); var rule = Assert.Single(module.Rules);
        Assert.Equal(0, module.ModuleIndex); Assert.Equal(2, module.InstanceIndex);
        Assert.Equal(161, rule.AttributeId); Assert.Equal("types:520:volume", rule.Value.Origin);
        Assert.Same(module.Module.TypeSource, rule.Value.Source);
        if (id == "mapped-match") Assert.True(app.Succeeded);
        else
        {
            HullHostAssertions.Error(host); HullHostAssertions.LaterLayers(host);
            if (id == "mapped-no-dogma")
            {
                Assert.Null(module.TypeDogma);
                Assert.Equal("SDE_RECORD_MISSING", Assert.Single(app.InstallationValidation!.Diagnostics).Code);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void Both_entries_obey_structure_charge_and_hull_boundaries(string id, bool explain)
    {
        var c = HullHostCases.All.Single(c => c.Id == id); var files = HullHostCases.Files(c, []);
        var request = HullHostCases.Request(c); var service = new EveNativeStaticService(files.Admit());
        var expected = HullValidationAssertions.Read("HullHostReference", id + ".json");
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        if (c.Independent)
        {
            Assert.Equal(EveNativeStaticState.InstanceRejected, host.State);
            HullJson.Equal(expected["Admission"]!["T114Failure"], HullHostCapture.Node(host.Instances.Error!), id);
            Assert.Null(host.Instances.Plan); Assert.Null(host.Charge); ChargeHostAssertions.Stopped(host);
            Assert.Null(expected["Sources"]); Assert.Null(expected["Actual"]!["PairSources"]);
            return;
        }
        var plan = Assert.IsType<EveFitInstancePlan>(host.Instances.Plan);
        HullHostSources.Verify(plan, files, request);
        using (var fixture = new EffectFixture(files, request))
            HullJson.Equal(expected["Sources"], HullHostCapture.Node(HullHostSources.Project(fixture)),
                id + "/sources");
        Assert.Same(plan, host.Charge!.Plan); Assert.Same(service.Data, plan.Data);
        if (id is "hull-bad-pair" or "source-pair-after" or "source-pair-before")
        {
            Assert.Equal(EveNativeStaticState.ChargeRejected, host.State); ChargeHostAssertions.Stopped(host);
            Assert.Equal(EveOrdinaryChargeStatus.Rejected, host.Charge.Status);
            // The original Host charge boundary is fixed; old Analyze's request-dependent first fault is not.
            var pairExpected = id == "source-pair-before"
                ? HullValidationAssertions.Read("HullHostReference", "source-pair-after.json") : expected;
            ChargeAssertions.Failure(pairExpected["Actual"]!["AnalyzeFailure"], host.Charge);
            ChargeAssertions.Sources(expected["Actual"]!["PairSources"]!, host.Charge);
            if (id == "source-pair-before")
                Assert.Equal("HULL_RESTRICTION_SOURCE",
                    expected["Actual"]!["AnalyzeFailure"]!["Code"]!.GetValue<string>());
            ChargeHostAssertions.Owned(host, service);
            return;
        }
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, host.Charge.Status);
        var app = host.Application!;
        HullValidationAssertions.Projection(expected["Actual"]!, app.HullValidation!);
        HullHostAssertions.Identity(host, service, files, request); HullHostAssertions.Error(host);
        if (id == "source-diagnostics")
        {
            Assert.NotEmpty(plan.Diagnostics); Assert.True(plan.DeclaredStates.Single(s =>
                s.InstanceId == "module.gyro1").Active);
            HullHostAssertions.EarlyStop(app);
        }
        else
        {
            var errors = expected["Actual"]!["Analysis"]!["Errors"]!;
            HullHostAssertions.LaterLayers(host);
            HullHostAssertions.Projections(plan, app, errors);
            Assert.Equal(id == "hull-installation" ? 5 : 4, app.InstallationValidation!.Slots.Count);
        }
    }
}
