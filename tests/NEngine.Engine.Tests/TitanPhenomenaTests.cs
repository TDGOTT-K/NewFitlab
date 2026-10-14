using NEngine.Check;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class TitanPhenomenaTests
{
    [Theory]
    [InlineData(11567, 43658)]
    [InlineData(3764, 43660)]
    [InlineData(671, 43662)]
    [InlineData(23773, 43664)]
    public void ExistingGroupAdmissionExcludesEveryAdditionalGeneratorBeforeEdges(int hull, int type)
    {
        foreach (var state in new[] { ModuleState.Offline, ModuleState.Online, ModuleState.Active })
        {
            var source = new FitModule(Rack.High, 0, type, state);
            var single = new FitInput(hull, [source], [], [], [], SkillProfile.AllFive);
            var expected = FitCompiler.Compile(Shared.Data, single);
            var actual = FitCompiler.Compile(Shared.Data, single with
                { Modules = [source, source with { Index = 1, State = ModuleState.Active }] });
            var issue = Assert.Single(actual.Issues, i => i.Code == "MODULE_GROUP_LIMIT");
            Assert.Equal((IssueSeverity.Error, "high:1"), (issue.Severity, issue.Path));
            Assert.Single(actual.Items, i => i.GroupId == 1815 && i.Kind == ItemKind.Module);
            Assert.Equal(expected.Edges, actual.Edges);
            Assert.Equal(expected.Evaluate().Items["ship"], actual.Evaluate().Items["ship"]);
        }
    }

    [Fact]
    public void StaticSubsetDoesNotClaimWholeEffectOrChangeSiblingCoverage()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6753);
        Assert.Equal((EffectCoverageCategory.Handler, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Contains("single-source static self-reception", entry.Reason);
        Assert.Contains("47374", entry.Reason);
        Assert.Contains("208/6765", entry.Reason);
        Assert.Equal(new[] { 43658, 43660, 43662, 43664 }, entry.TypeIds);
        foreach (var id in new[] { 208, 6765 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void EveryPublishedGeneratorUsesCapturedHullAndFilteredModuleValues()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var files = Directory.GetFiles(Path.Combine(root, "cases/fits"), "inventory-phenomena-self-*.json");
        Assert.Equal(8, files.Length);
        foreach (var file in files)
        {
            var input = CaseFiles.ReadCase(file);
            var parsed = Eft.Parse(Shared.Data, input.Eft, SkillProfile.AllFive);
            Assert.Empty(parsed.Errors);
            var fit = FitCompiler.Compile(Shared.Data,
                CaseFiles.WithStates(parsed.Fit!, input.States, input.DroneActive));
            var result = fit.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            var reference = CaseFiles.ReadReference(root, "pyfa", input.Id)!;
            var source = Assert.Single(fit.Items, i => i.Path == "high:0");
            var edges = fit.Edges.Where(e => e.EffectId == 6753).ToArray();
            Assert.Equal(source.State == ModuleState.Active, edges.Length > 0);
            foreach (var edge in edges)
            {
                var item = fit.Items[edge.Target.Item];
                Assert.Equal(reference.Items[item.Path!][edge.Target.Attribute],
                    result.Attribute(item.Path!, edge.Target.Attribute), 9);
                Assert.Equal(source.Index, edge.SourceItem);
                if (item.Kind == ItemKind.Module)
                    Assert.True(edge.Target.Attribute switch
                    {
                        68 => item.Skills.Contains(3422),
                        84 => item.Skills.Contains(16069),
                        54 => item.GroupId is 53 or 74,
                        _ => false,
                    });
            }
            foreach (var path in new[] { "high:0", "high:1", "high:2", "high:3", "low:1", "med:0" })
                if (reference.Items.TryGetValue(path, out var attrs))
                    foreach (var id in new[] { 68, 84, 54, 73, 2535 })
                        if (attrs.TryGetValue(id, out var value))
                            Assert.Equal(value, result.Attribute(path, id), 9);
            Assert.Contains(fit.Edges, e => e.EffectId == 6765 && e.Target.Item == source.Index
                && e.Target.Attribute == 2535);
        }
    }
}
