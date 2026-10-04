using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Charge;
using NEngine.Integration.Tests.Host.Static.Ordinary.Installation;
using NEngine.Integration.Tests.Host.Static.Ordinary.Skills;
using NEngine.Integration.Tests.NativeFitting.HullHostReference;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.HullValidation;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Hull;

internal static class HullHostAssertions
{
    internal static void Identity(ChargeHostView host, EveNativeStaticService service,
        StaticDataFixture files, JsonObject request)
    {
        var plan = Assert.IsType<EveFitInstancePlan>(host.Instances.Plan);
        var hull = Assert.IsType<EveOrdinaryHullResult>(host.Application!.HullValidation);
        Assert.Same(service.Data, plan.Data); Assert.Same(plan, host.Charge!.Plan);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, host.Charge.Status);
        HullValidationAssertions.Identity(plan, hull, files);
        HullHostSources.Verify(plan, files, request);
        Closed(hull);
    }

    internal static void Closed(EveOrdinaryHullResult hull)
    {
        SkillHostAssertions.Closed(hull.CheckedModules); SkillHostAssertions.Closed(hull.Diagnostics);
        foreach (var module in hull.CheckedModules) SkillHostAssertions.Closed(module.Rules);
        foreach (var diagnostic in hull.Diagnostics) SkillHostAssertions.Closed(diagnostic.Details.Dependencies);
    }

    internal static void Error(ChargeHostView host)
    {
        Assert.Equal(EveNativeStaticState.ApplicationRejected, host.State); SkillHostTests.Rejected(host);
        var app = host.Application!; var hull = app.HullValidation!;
        Assert.Equal(EveOrdinaryEffectFailure.Hull, app.Error!.Category);
        Assert.Null(app.Error.CoverageIndex); Assert.Null(app.Error.Declaration);
        if (hull.SourceFault is { } fault)
        {
            Assert.Equal(fault.Code, app.Error.Code);
            Assert.Equal($"instances[{fault.InstanceIndex}]/attributes[{fault.AttributeId}]", app.Error.Path);
        }
        else
        {
            Assert.Equal("HULL_RESTRICTION", app.Error.Code);
            Assert.Equal(hull.Diagnostics[0].Details.FieldPath, app.Error.Path);
        }
    }

    internal static void EarlyStop(EveOrdinaryEffectResult app)
    {
        Assert.Equal(EveOrdinaryHullStatus.SourceFault, app.HullValidation!.Status);
        Assert.Empty(app.StateDiagnostics); Assert.Empty(app.SkillDiagnostics);
        Assert.Null(app.InstallationValidation); Assert.Empty(app.Coverage); Assert.Empty(app.SemanticBindings);
        Assert.Null(app.Plan);
    }

    internal static void LaterLayers(ChargeHostView host)
    {
        var app = host.Application!; var plan = host.Instances.Plan!;
        Assert.Same(plan, app.InstallationValidation!.Instances);
        OrdinaryAssertions.Coverage(plan, app); OrdinaryAssertions.Pending(plan);
        StateAssertions.Origins(plan, app.StateDiagnostics);
        InstallationHostAssertions.Origins(app.InstallationValidation);
        SkillHostAssertions.Projection(plan, app, null);
    }

    internal static void Projections(EveFitInstancePlan plan, EveOrdinaryEffectResult app, JsonNode errors)
    {
        SkillHostAssertions.Projection(plan, app, errors);
        HullJson.Equal(Filter(errors, "MODULE_"), HullHostCapture.Node(app.StateDiagnostics.Select(d =>
            new { d.Code, d.Message, d.InstanceId, d.Details })), "state");
        HullJson.Equal(Filter(errors, "SLOT_", "RIG_"),
            HullHostCapture.Node(app.InstallationValidation!.Diagnostics.Select(d =>
                new { d.Code, d.Message, d.InstanceId, d.Details })), "installation");
    }

    private static JsonArray Filter(JsonNode errors, params string[] prefixes) => new(errors.AsArray()
        .Where(e => prefixes.Any(p => e!["Code"]!.GetValue<string>().StartsWith(p, StringComparison.Ordinal)))
        .Select(e => e!.DeepClone()).ToArray());
}
