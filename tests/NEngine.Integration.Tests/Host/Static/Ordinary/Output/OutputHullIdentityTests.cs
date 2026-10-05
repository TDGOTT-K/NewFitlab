using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

public sealed class OutputHullIdentityTests
{
    [Theory]
    [InlineData("group-match", EveOrdinaryHullStatus.LimitedComplete)]
    [InlineData("group-mismatch", EveOrdinaryHullStatus.Rejected)]
    [InlineData("zero", EveOrdinaryHullStatus.SourceFault)]
    public void Actual_hull_module_and_fault_identity_are_preserved_in_both_outputs(
        string id, EveOrdinaryHullStatus status)
    {
        var c = HullCases.All.Single(c => c.Id == id); var files = HullCases.Files(c, []); files.Seal();
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(HullCases.Request(c)));
        using var value = JsonDocument.Parse(EveOrdinaryStaticOutput.Serialize(run.Value));
        using var explanation = JsonDocument.Parse(EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation));
        Check(value.RootElement, run.Value.Application!.HullValidation!, status);
        Check(explanation.RootElement.GetProperty("result"), run.Explanation.Application!.HullValidation!, status);
        Assert.Equal("Module#id ModuleIndex InstanceIndex InstanceId TypeDogma Rules",
            OutputSchema.For(nameof(EveOrdinaryHullModule)));
        OutputModelAssertions.Check(run);
    }

    private static void Check(JsonElement output, EveOrdinaryHullResult hull, EveOrdinaryHullStatus status)
    {
        Assert.Equal(status, hull.Status); Assert.NotEmpty(hull.CheckedModules);
        var json = output.GetProperty("application").GetProperty("hullValidation");
        var modules = json.GetProperty("checkedModules");
        Assert.Equal(hull.CheckedModules.Count, modules.GetArrayLength());
        for (var i = 0; i < hull.CheckedModules.Count; i++) Module(modules[i], hull.CheckedModules[i]);
        var diagnostics = json.GetProperty("diagnostics");
        Assert.Equal(hull.Diagnostics.Count, diagnostics.GetArrayLength());
        for (var i = 0; i < hull.Diagnostics.Count; i++)
        {
            var diagnostic = hull.Diagnostics[i];
            Assert.Contains(diagnostic.Origin, hull.CheckedModules);
            Assert.Equal(diagnostic.InstanceId, diagnostics[i].GetProperty("instanceId").GetString());
            Module(diagnostics[i].GetProperty("origin"), diagnostic.Origin);
        }
        if (status == EveOrdinaryHullStatus.Rejected) Assert.NotEmpty(hull.Diagnostics);
        if (status == EveOrdinaryHullStatus.SourceFault)
        {
            var fault = hull.SourceFault; Assert.NotNull(fault);
            var row = json.GetProperty("sourceFault");
            Assert.Equal(fault.Module.Id, row.GetProperty("module").GetString());
            Assert.Equal(fault.ModuleIndex, row.GetProperty("moduleIndex").GetInt32());
            Assert.Equal(fault.InstanceIndex, row.GetProperty("instanceIndex").GetInt32());
            Assert.Equal(fault.InstanceId, row.GetProperty("instanceId").GetString());
            Assert.NotEqual(fault.Module.Id, fault.InstanceId);
        }
        else Assert.Equal(JsonValueKind.Null, json.GetProperty("sourceFault").ValueKind);
    }

    private static void Module(JsonElement json, EveOrdinaryHullModule module)
    {
        Assert.Equal(new[] { "module", "moduleIndex", "instanceIndex", "instanceId", "typeDogma", "rules" },
            json.EnumerateObject().Select(p => p.Name));
        Assert.Equal(module.Module.Id, json.GetProperty("module").GetString());
        Assert.Equal(module.ModuleIndex, json.GetProperty("moduleIndex").GetInt32());
        Assert.Equal(module.InstanceIndex, json.GetProperty("instanceIndex").GetInt32());
        Assert.Equal(module.InstanceId, json.GetProperty("instanceId").GetString());
        Assert.NotEqual(module.Module.Id, module.InstanceId);
    }
}
