using System.Reflection;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Charge;
using NEngine.Integration.Tests.Host.Static.Ordinary.Skills;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.HullValidation;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Hull;

public sealed class HullBoundaryTests
{
    [Fact]
    public void Original_compile_and_data_binding_never_run_hull_validation()
    {
        foreach (var c in HullCases.All)
        {
            var files = HullCases.Files(c, []);
            var plan = HullValidationAssertions.Plan(files, HullCases.Request(c));
            var original = EveOrdinaryEffectApplication.Compile(plan, plan.Data);
            Assert.Null(original.HullValidation); Assert.Null(original.InstallationValidation);
            Assert.Empty(original.SkillDiagnostics);
            OrdinaryAssertions.Coverage(plan, original);
            var other = new StaticDataFixture().Admit();
            // The unsealed original manifest is a different identity from these sealed control files.
            var mismatch = EveOrdinaryEffectApplication.CompileWithInstallation(plan, other);
            Assert.Equal(EveOrdinaryEffectFailure.DataBinding, mismatch.Error!.Category);
            Assert.Equal("DATA_BINDING", mismatch.Error.Code); Assert.Equal("data", mismatch.Error.Path);
            Assert.Null(mismatch.Error.CoverageIndex); Assert.Null(mismatch.HullValidation);
            Assert.Empty(mismatch.StateDiagnostics); Assert.Empty(mismatch.SkillDiagnostics);
            Assert.Null(mismatch.InstallationValidation); Assert.Empty(mismatch.Coverage);
            Assert.Empty(mismatch.SemanticBindings); Assert.Null(mismatch.Plan);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Ordinary_rejection_keeps_state_skill_installation_and_semantic_errors(bool explain)
    {
        var files = SyntheticFiles(); files.Seal();
        var request = SyntheticRequest(); var service = new EveNativeStaticService(files.Admit());
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        HullHostAssertions.Error(host); HullHostAssertions.LaterLayers(host);
        var app = host.Application!; var hull = app.HullValidation!;
        HullValidationAssertions.Identity(host.Instances.Plan!, hull, files);
        Assert.Equal(2, hull.Diagnostics.Count); Assert.Equal(2, hull.CheckedModules.Count);
        Assert.Equal(new[] { "a", "b" }, hull.Diagnostics.Select(d => d.InstanceId));
        Assert.Equal(4, app.StateDiagnostics.Count); Assert.Equal(6, app.SkillDiagnostics.Count);
        Assert.Single(app.InstallationValidation!.Diagnostics);
        Assert.Equal("SLOT_OCCUPIED", app.InstallationValidation.Diagnostics[0].Code);
        Assert.Equal(4, app.Coverage.Count); Assert.Equal(2, app.Coverage.Count(c => c.Error is not null));
        Assert.All(app.Coverage.Where(c => c.Error is not null),
            c => Assert.Equal("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", c.Error!.Code));
        Assert.Equal(2, app.SemanticBindings.Count);
        Assert.All(app.SemanticBindings,
            b => Assert.Equal(EveSemanticBindingState.UnverifiedSignature, b.BindingState));
        HullHostAssertions.Closed(hull);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Source_fault_keeps_rejected_prefix_and_stops_before_every_later_layer(bool explain)
    {
        var files = SyntheticFiles();
        var types = ApplicationFixture.Rows(files, "types"); types.Add(InstanceFixture.Type(21, 20));
        InstanceFixture.Rows(files, "types", types.ToArray());
        var dogma = ApplicationFixture.Rows(files, "typeDogma"); dogma.Add(InstanceFixture.Dogma(21, (1298, 0)));
        InstanceFixture.Rows(files, "typeDogma", dogma.ToArray()); files.Seal();
        var request = SyntheticRequest(); request["items"]![1]!["typeId"] = 21;
        var last = request["items"]![0]!.DeepClone(); last["id"] = "c"; request["items"]!.AsArray().Add(last);
        var service = new EveNativeStaticService(files.Admit());
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        HullHostAssertions.Error(host); HullHostAssertions.EarlyStop(host.Application!);
        var hull = host.Application!.HullValidation!;
        HullValidationAssertions.Identity(host.Instances.Plan!, hull, files);
        Assert.Equal("a", Assert.Single(hull.Diagnostics).InstanceId);
        Assert.Equal("module.a", Assert.Single(hull.CheckedModules).Module.Id);
        var fault = Assert.IsType<EveOrdinaryHullSourceFault>(hull.SourceFault);
        Assert.Equal("b", fault.InstanceId); Assert.Equal(1, fault.ModuleIndex); Assert.Equal(3, fault.InstanceIndex);
        Assert.Equal(1298, fault.AttributeId); Assert.Same(hull.SourceFault, fault);
        HullHostAssertions.Closed(hull);
    }

    [Fact]
    public void Real_seven_and_eight_argument_constructors_preserve_original_references()
    {
        var files = HullCases.Files(new("group-mismatch", Group: 26), []);
        var plan = HullValidationAssertions.Plan(files, HullCases.Request(new("group-mismatch")));
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(plan, plan.Data);
        var coverage = new List<EveOrdinaryEffectCoverage>(); var bindings = new List<EveDeclarativeSemanticBinding>();
        object?[] seven = [null, app.Error, coverage, bindings, app.StateDiagnostics,
            app.InstallationValidation, app.SkillDiagnostics];
        var old = Construct(seven);
        Assert.Null(old.HullValidation);
        var made = Construct([.. seven, app.HullValidation]);
        foreach (var result in new[] { old, made })
        {
            Assert.Same(app.Error, result.Error); Assert.Same(app.StateDiagnostics, result.StateDiagnostics);
            Assert.Same(app.InstallationValidation, result.InstallationValidation);
            Assert.Same(app.SkillDiagnostics, result.SkillDiagnostics);
        }
        Assert.Same(app.HullValidation, made.HullValidation); Assert.Same(plan, made.HullValidation!.Plan);
        Assert.Same(app.HullValidation!.CheckedModules, made.HullValidation.CheckedModules);
        Assert.Same(app.HullValidation.Diagnostics, made.HullValidation.Diagnostics);
        // The source-fault constructor must retain the exact fault object, including its prefix.
        var faultPlan = HullValidationAssertions.Plan(HullCases.Files(new("zero", Group: 0), []),
            HullCases.Request(new("zero")));
        var faultApp = EveOrdinaryEffectApplication.CompileWithInstallation(faultPlan, faultPlan.Data);
        var faultMade = Construct([null, faultApp.Error, coverage, bindings, faultApp.StateDiagnostics,
            null, faultApp.SkillDiagnostics, faultApp.HullValidation]);
        Assert.Same(faultApp.HullValidation, faultMade.HullValidation);
        Assert.Same(faultApp.HullValidation!.SourceFault, faultMade.HullValidation!.SourceFault);
        Assert.All(typeof(EveOrdinaryEffectResult).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic),
            c => Assert.All(c.GetParameters(), p => Assert.False(p.IsOptional)));
        Assert.Empty(typeof(EveOrdinaryEffectResult).GetConstructors());
        Assert.All(typeof(EveOrdinaryEffectResult).GetProperties(), p => Assert.Null(p.SetMethod));
    }

    [Fact]
    public void Interleaving_and_input_mutation_preserve_closed_original_results()
    {
        var files = HullCases.Files(new("group-mismatch", Group: 26), []); files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        var request = HullCases.Request(new("group-mismatch")); var bytes = InstanceFixture.Bytes(request);
        var first = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        var hull = first.Application!.HullValidation!; var diagnostic = Assert.Single(hull.Diagnostics);
        Array.Fill(bytes, (byte)0); request["items"] = new JsonArray();
        var empty = service.ExplainOrdinaryInitialEvaluation(InstanceFixture.Bytes(request), [new("ship", 37)]);
        var repeat = service.EvaluateOrdinary(InstanceFixture.Bytes(HullCases.Request(new("group-mismatch"))), null!);
        Assert.Equal(EveNativeStaticState.Evaluated, empty.State);
        Assert.Empty(empty.Application!.HullValidation!.CheckedModules);
        OrdinaryAssertions.Identity(empty.InstanceAdmission, empty.Application, empty.GraphAdmission!.Query!);
        OrdinaryAssertions.Explanation(empty.Explanation!);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, first.State); Assert.Equal(first.State, repeat.State);
        Assert.Same(hull, first.Application.HullValidation); Assert.Same(diagnostic, Assert.Single(hull.Diagnostics));
        Assert.NotSame(hull, repeat.Application!.HullValidation);
        HullJson.Equal(Node(hull), Node(repeat.Application.HullValidation!), "interleaved hull");
        HullHostAssertions.Closed(hull);
        Assert.Null(first.GraphAdmission); Assert.Null(first.Explanation);
    }

    private static JsonNode Node(EveOrdinaryHullResult hull)
        => NativeFitting.HullHostReference.HullHostCapture.Node(hull.Diagnostics.Select(d =>
            new { d.Code, d.Message, d.InstanceId, d.Details }));

    private static EveOrdinaryEffectResult Construct(object?[] arguments)
        => (EveOrdinaryEffectResult)Activator.CreateInstance(typeof(EveOrdinaryEffectResult),
            BindingFlags.Instance | BindingFlags.NonPublic, null, arguments, null)!;

    private static JsonObject SyntheticRequest()
    {
        var request = ApplicationFixture.Request(active: true, hot: true);
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var second = request["items"]![0]!.DeepClone(); second["id"] = "b";
        request["items"]!.AsArray().Add(second); return request;
    }

    private static StaticDataFixture SyntheticFiles()
    {
        var files = ApplicationFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "LocationRequiredSkillModifier", skill: 3319)]);
        var units = ApplicationFixture.Rows(files, "dogmaUnits");
        units.Add(new JsonObject { ["_key"] = 115, ["name"] = "Group" });
        InstanceFixture.Rows(files, "dogmaUnits", units.ToArray());
        var attributes = ApplicationFixture.Rows(files, "dogmaAttributes");
        var rule = InstanceFixture.Attribute(1298, 115); rule["name"] = "canFitShipGroup1"; attributes.Add(rule);
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        var dogma = ApplicationFixture.Rows(files, "typeDogma");
        dogma.Single(d => d["_key"]!.GetValue<int>() == 20)["dogmaAttributes"]!.AsArray().Add(
            new JsonObject { ["attributeID"] = 1298, ["value"] = 26 });
        InstanceFixture.Rows(files, "typeDogma", dogma.ToArray()); return files;
    }
}
