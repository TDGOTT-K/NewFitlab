using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class RapidApplicationTests
{
    [Theory]
    [InlineData(MissileApplication.RapidVersion)]
    [InlineData(MissileApplication.AdvancedLightVersion)]
    [InlineData(MissileApplication.AutoTargetingLightVersion)]
    [InlineData(MissileApplication.AutoTargetingHeavyVersion)]
    [InlineData(MissileApplication.AutoTargetingCruiseVersion)]
    [InlineData(MissileApplication.RapidAutoTargetingLightVersion)]
    [InlineData(MissileApplication.RapidAutoTargetingHeavyVersion)]
    public async Task PhysicalBoundariesAndErrorsAgreeAcrossRealHostAndMcp(string version)
    {
        var basis = RocketApplicationTests.Request(
            RocketApplicationTests.Fixture(version)["samples"]![0]!, version: version);
        var rapidHeavyAuto = version == MissileApplication.RapidAutoTargetingHeavyVersion;
        var rapidAuto = rapidHeavyAuto || version == MissileApplication.RapidAutoTargetingLightVersion;
        var autoCruise = rapidAuto || version == MissileApplication.AutoTargetingCruiseVersion;
        var autoHeavy = autoCruise || version == MissileApplication.AutoTargetingHeavyVersion;
        var auto = autoHeavy || version == MissileApplication.AutoTargetingLightVersion;
        var advanced = auto || version == MissileApplication.AdvancedLightVersion;
        (int Module, int? Charge, ModuleState State, string Status, string? Reason, int Hull)[] cases = [
            (1875, 210, ModuleState.Online, "unavailable", "inactiveSource", 621),
            (1875, 210, ModuleState.Offline, "unavailable", "inactiveSource", 621),
            (1875, null, ModuleState.Active, "unavailable", "unloadedSource", 621),
            (33448, 209, ModuleState.Online, "unavailable", "inactiveSource", 638),
            (33448, 209, ModuleState.Offline, "unavailable", "inactiveSource", 638),
            (33448, null, ModuleState.Active, "unavailable", "unloadedSource", 638),
            (1875, 1810, ModuleState.Active, rapidAuto ? "available" : "unsupported",
                rapidAuto ? null : "unsupportedSourceFamily", 621),
            (1877, 1810, ModuleState.Active, rapidAuto ? "available" : "unsupported",
                rapidAuto ? null : "unsupportedSourceFamily", 621),
            (1877, 1810, ModuleState.Online, "unavailable", "inactiveSource", 621),
            (1877, 1810, ModuleState.Offline, "unavailable", "inactiveSource", 621),
            (1877, null, ModuleState.Active, "unavailable", "unloadedSource", 621),
            (1877, 1818, ModuleState.Active, "unavailable", "unloadedSource", 621),
            (1877, 1826, ModuleState.Active, "unavailable", "unloadedSource", 621),
            (33448, 1818, ModuleState.Active, rapidHeavyAuto ? "available" : "unsupported",
                rapidHeavyAuto ? null : "unsupportedSourceFamily", 638),
            (33450, 1818, ModuleState.Active, rapidHeavyAuto ? "available" : "unsupported",
                rapidHeavyAuto ? null : "unsupportedSourceFamily", 638),
            (33450, 1818, ModuleState.Online, "unavailable", "inactiveSource", 638),
            (33450, 1818, ModuleState.Offline, "unavailable", "inactiveSource", 638),
            (33450, null, ModuleState.Active, "unavailable", "unloadedSource", 638),
            (33450, 1810, ModuleState.Active, "unavailable", "unloadedSource", 638),
            (33450, 1826, ModuleState.Active, "unavailable", "unloadedSource", 638),
            (2404, 24495, ModuleState.Active, advanced ? "available" : "unsupported",
                advanced ? null : "unsupportedSourceFamily", 32876),
            (2404, 24495, ModuleState.Online, "unavailable", "inactiveSource", 32876),
            (2404, 24495, ModuleState.Offline, "unavailable", "inactiveSource", 32876),
            (2404, null, ModuleState.Active, "unavailable", "unloadedSource", 32876),
            (2404, 1810, ModuleState.Active, auto ? "available" : "unsupported",
                auto ? null : "unsupportedSourceFamily", 32876),
            (499, 1810, ModuleState.Active, auto ? "available" : "unsupported",
                auto ? null : "unsupportedSourceFamily", 32876),
            (2404, 1810, ModuleState.Online, "unavailable", "inactiveSource", 32876),
            (2404, 1810, ModuleState.Offline, "unavailable", "inactiveSource", 32876),
            (501, 1818, ModuleState.Active, autoHeavy ? "available" : "unsupported",
                autoHeavy ? null : "unsupportedSourceFamily", 621),
            (2410, 1818, ModuleState.Active, autoHeavy ? "available" : "unsupported",
                autoHeavy ? null : "unsupportedSourceFamily", 621),
            (2410, 1818, ModuleState.Online, "unavailable", "inactiveSource", 621),
            (2410, 1818, ModuleState.Offline, "unavailable", "inactiveSource", 621),
            (2410, null, ModuleState.Active, "unavailable", "unloadedSource", 621),
            (2410, 1810, ModuleState.Active, "unavailable", "unloadedSource", 621),
            (13320, 1826, ModuleState.Active, autoCruise ? "available" : "unsupported",
                autoCruise ? null : "unsupportedSourceFamily", 638),
            (19739, 1826, ModuleState.Active, autoCruise ? "available" : "unsupported",
                autoCruise ? null : "unsupportedSourceFamily", 638),
            (19739, 1826, ModuleState.Online, "unavailable", "inactiveSource", 638),
            (19739, 1826, ModuleState.Offline, "unavailable", "inactiveSource", 638),
            (19739, null, ModuleState.Active, "unavailable", "unloadedSource", 638),
            (19739, 1818, ModuleState.Active, "unavailable", "unloadedSource", 638),
            (32444, 1826, ModuleState.Active, "unsupported", "unsupportedSourceFamily", 19726),
            (32461, 1810, ModuleState.Active, "unsupported", "unsupportedSourceFamily", 32876),
            (32461, 210, ModuleState.Active, "unsupported", "unsupportedSourceFamily", 32876),
            (27914, 27912, ModuleState.Active, "unsupported", "unsupportedSourceFamily", 12032),
            (20539, 17859, ModuleState.Active, "unsupported", "unsupportedSourceFamily", 19726),
            (32444, 32436, ModuleState.Active, "unsupported", "unsupportedSourceFamily", 19726),
            (37288, 267, ModuleState.Active, "unsupported", "unsupportedSourceFamily", 19726),
            (1877, 209, ModuleState.Active, "unavailable", "unloadedSource", 621),
            (33450, 210, ModuleState.Active, "unavailable", "unloadedSource", 638),
            (499, 24495, ModuleState.Active, "unavailable", "unloadedSource", 32876) ];
        var session = new FittingSession(Shared.Data);
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var (module, charge, state, status, reason, hull) in cases)
        {
            var request = basis with { Fit = basis.Fit with
                { HullTypeId = hull, Modules = [new(Rack.High, 0, module, state, charge)] } };
            var admission = session.EvaluateFit(new FitEvaluator(session).Admit(request.Fit), out var compiled);
            var response = await host.Query("fit.missileApplication", request);
            var tool = await mcp.Tool("fit.missileApplication", request);
            if ((reason == "unloadedSource" && charge.HasValue) || (module == 32444 && charge == 1826))
            {
                Assert.Contains(admission.Issues, i => i.Severity == IssueSeverity.Error
                    && i.Code == "CHARGE_GROUP_MISMATCH");
                var source = Assert.Single(compiled.Items, i => i.Path == "high:0" && i.Kind == ItemKind.Module);
                Assert.True(source.Other < 0);
            }
            else
            {
                // Exclusions must reach the producer: bombs use Manticore, capital sources use Phoenix.
                Assert.DoesNotContain(admission.Issues, i => i.Severity == IssueSeverity.Error);
                var source = Assert.Single(compiled.Items, i => i.Path == "high:0" && i.Kind == ItemKind.Module);
                if (charge.HasValue) Assert.True(source.Other >= 0);
            }
            Assert.Null(response["error"]); Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            var result = response["result"]!;
            if (status == "available") Assert.NotNull(result["values"]); else Assert.Null(result["values"]);
            Assert.Equal(status, (string?)result["status"]); Assert.Equal(reason, (string?)result["reason"]);
            Assert.True(JsonNode.DeepEquals(result, tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(result, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
        }
    }
}
