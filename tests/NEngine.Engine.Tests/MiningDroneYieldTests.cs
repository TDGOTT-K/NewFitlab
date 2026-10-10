using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(FitPerformanceCollection))]
public sealed class MiningDroneYieldTests
{
    [Fact]
    public void MutatedMiningFamiliesNeverReceivePassiveSpecializationDamageEdges()
    {
        var skill = new FitItem(0, ItemKind.Skill, 60515, 16, 0, null, ModuleState.Online, -1, 5, new HashSet<int>());
        foreach (var id in new[] { 90614, 90618, 90621, 90622 })
        foreach (var state in new[] { ModuleState.Online, ModuleState.Active })
        {
            var type = Shared.Data.Type(id);
            var required = Shared.Data.RequiredSkills(type).ToArray().Select(s => s.SkillTypeId).ToHashSet();
            // Selector test only: no unbound template is compiled as a legal mutated fit.
            var drone = new FitItem(1, ItemKind.Drone, id, type.CategoryId, type.GroupId, "drone:0",
                state, -1, 0, required);
            Assert.Contains(60515, required);
            var edges = new List<Edge>();
            SpecialEffects.Handlers[1730](Shared.Data, new EdgeSink(edges, [skill, drone], 0, 1730));
            Assert.Empty(edges);
        }
    }

    [Fact]
    public void AdoptedSourceYieldsMatchActualPyfaCapturesIncludingRookieDisagreement()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var files = Directory.GetFiles(Path.Combine(root, "cases/fits"), "inventory-mining-drone-*.json");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var c = CaseFiles.ReadCase(file);
            var input = Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!;
            var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(input, c.States, c.DroneActive));
            Assert.Empty(fit.Issues);
            var expected = CaseFiles.ReadReference(root, "pyfa", c.Id)!;
            var actual = fit.Evaluate();
            Assert.Equal(expected.Items["drone:0"][77], actual.Items["drone:0"][77], precision: 9);
        }
    }
}
