using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CatalogCapabilitiesTests
{
    [Fact]
    public void CapabilitiesMatchPinnedSdeGoldensIncludingAbsentAndNonApplicableFacts()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))) root = root.Parent!;
        var samples = JsonNode.Parse(File.ReadAllText(Path.Combine(root.FullName,
            "tests/fixtures/fit-eval-v1/capabilities.response.json")))!.AsArray();
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        foreach (var sample in samples)
        {
            var line = JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, method = "catalog.type",
                @params = sample!["request"] }, FitEvalContract.Json);
            var actual = JsonNode.Parse(server.ProcessLine(line)!)!["result"]!;
            foreach (var field in sample["response"]!.AsObject())
                Assert.True(JsonNode.DeepEquals(field.Value, actual[field.Key]),
                    $"{sample["name"]}: {field.Key}");
        }
    }

    [Theory]
    [InlineData(587, 2048, 2)] // passive, effect16 must not imply activation
    [InlineData(587, 438, 4)] // active + overload
    [InlineData(587, 527, 4)] // targeted + overload
    [InlineData(587, 482, 3)] // targeted, no overload
    [InlineData(587, 30987, 2)] // rig
    [InlineData(29984, 45601, 2)] // subsystem
    [InlineData(35832, 35922, 3)] // structure module
    public void MetadataIsASubsetOfActualTypedAndHostAdmission(int hull, int type, int meaningful)
    {
        var info = new FittingCatalog(Shared.Data).Type(type);
        Assert.Equal(meaningful, info.MetadataStates!.Count);
        Assert.Equal(info.MetadataStates, info.AcceptedStates);
        Assert.All(info.MetadataStates, state => Assert.Contains(state, info.AcceptedStates!));
        var evaluator = new FitEvaluator(new FittingSession(Shared.Data));
        foreach (var state in info.AcceptedStates!)
        {
            var module = new FitModule(info.Rack!.Value, 0, type, state);
            var compiled = FitCompiler.Compile(Shared.Data, Fit(hull, [module]));
            Assert.Contains(compiled.Items, item => item.TypeId == type && item.State == state);
            Assert.DoesNotContain(compiled.Issues, issue => issue.Severity == IssueSeverity.Error);
            var response = evaluator.Evaluate(new(FitEvalContract.Version, hull,
                [new(module.Rack, 0, type, state)], [], [], [], SkillProfile.AllFive));
            Assert.Contains(FitInput.Path(module), response.Items.Keys);
        }
        foreach (var state in Enum.GetValues<ModuleState>().Except(info.AcceptedStates!))
        {
            var response = evaluator.Evaluate(new(FitEvalContract.Version, hull,
                [new(info.Rack!.Value, 0, type, state)], [], [], [], SkillProfile.AllFive));
            Assert.DoesNotContain($"{info.Rack.Value.ToString().ToLowerInvariant()}:0", response.Items.Keys);
            var issue = Assert.Single(response.Issues, i => i.Code == "MODULE_STATE_UNSUPPORTED");
            Assert.Contains($"module {type}, requested state {state}", issue.Message);
        }
        var invalid = FitCompiler.Compile(Shared.Data,
            Fit(hull, [new(info.Rack!.Value, 0, type, (ModuleState)255)]));
        Assert.Contains(invalid.Issues, issue => issue.Code == "MODULE_STATE_INVALID");
        Assert.DoesNotContain(invalid.Items, item => item.TypeId == type);
    }

    [Theory]
    [InlineData(587)]
    [InlineData(29984)]
    [InlineData(35832)]
    public void BareHullLayoutMatchesPhysicalSlotAdmission(int hull)
    {
        var info = new FittingCatalog(Shared.Data).Type(hull);
        var slots = info.Slots!;
        double?[] counts = [slots.Low, slots.Med, slots.High, slots.Rig, slots.Sub];
        foreach (var rack in Enum.GetValues<Rack>())
        {
            if (counts[(int)rack] is not { } count) continue; // null does not claim a capacity
            foreach (var index in new[] { (int)count - 1, (int)count }.Where(i => i >= 0))
            {
                var compiled = FitCompiler.Compile(Shared.Data,
                    Fit(hull, [new(rack, index, -1, ModuleState.Offline)]));
                Assert.Equal(index == count, compiled.Issues.Any(issue => issue.Code == "SLOT_OVERFLOW"));
                var path = $"{rack.ToString().ToLowerInvariant()}:{index}";
                Assert.Equal(index < count, compiled.Items.Any(item => item.Path == path));
            }
        }
        Assert.Contains("subsystem.contributions", info.Unsupported);
    }

    [Theory]
    [InlineData(2889, true, "TURRET_OVERFLOW")]
    [InlineData(499, false, "LAUNCHER_OVERFLOW")]
    public void NativeHardpointsMatchWeaponAdmission(int weapon, bool turret, string code)
    {
        var hull = Shared.Data.Type(628); // Arbitrator has spare high slots beyond both hardpoint counts
        var points = new FittingCatalog(Shared.Data).Type(hull.TypeId).Hardpoints!;
        var count = (int)(turret ? points.Turret : points.Launcher)!.Value;
        var modules = Enumerable.Range(0, count + 1)
            .Select(i => new FitModule(Rack.High, i, weapon, ModuleState.Offline)).ToArray();
        var compiled = FitCompiler.Compile(Shared.Data, Fit(hull.TypeId, modules));
        Assert.Equal($"high:{count}", Assert.Single(compiled.Issues, issue => issue.Code == code).Path);
        Assert.Equal(count, compiled.Items.Count(item => item.Kind == ItemKind.Module));
    }

    private static FitInput Fit(int hull, IReadOnlyList<FitModule> modules)
        => new(hull, modules, [], [], [], SkillProfile.AllFive);
}
