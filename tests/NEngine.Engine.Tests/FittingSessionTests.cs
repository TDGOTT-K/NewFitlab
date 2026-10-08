using NEngine.Dogma.Fit;
using NEngine.Host;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FittingSessionTests
{
    [Theory]
    [InlineData(ModuleState.Active, 5)]
    [InlineData(ModuleState.Offline, 0)]
    public void HostMatchesDogmaAndReusesLoadedData(ModuleState state, int level)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))) root = root.Parent!;
        var session = FittingSession.LoadStatic(3503375, root.FullName);
        Assert.Equal(3503375, session.Data.Build);
        var data = session.Data;
        var fit = Eft.Parse(data, "[Rifter, Host]\n200mm AutoCannon II,Hail S\n1MN Afterburner II",
            new SkillProfile(new Dictionary<int, int>(), level)).Fit!;
        fit = fit with { Modules = fit.Modules.Select(m => m with { State = state }).ToArray() };
        var direct = FitCompiler.Compile(data, fit);
        var expected = direct.Evaluate();
        var actual = session.EvaluateFit(fit, out var compiled);
        Assert.Same(data, compiled.Data);
        Assert.Equal(direct.Slots, compiled.Slots);
        Assert.Equal(direct.Items.Select(i => (i.Path, i.TypeId)), compiled.Items.Select(i => (i.Path, i.TypeId)));
        for (var i = 0; i < direct.Edges.Count; i++)
        {
            var edge = direct.Edges[i];
            Assert.Equal(edge.Formula, compiled.Edges[i].Formula);
            Assert.Equal(edge with { Formula = null }, compiled.Edges[i] with { Formula = null });
        }
        Assert.Equal(direct.Edges.Count, compiled.Edges.Count);
        foreach (var (path, attributes) in expected.Items) Assert.Equal(attributes, actual.Items[path]);
        Assert.Equal(expected.Stats, actual.Stats);
        Assert.Equal(expected.Issues, actual.Issues);
        Assert.Equal(actual.Stats, session.EvaluateFit(fit).Stats);
        session.EvaluateFit(fit with { Modules = [] }, out var next);
        Assert.Same(data, next.Data);
    }

    [Fact]
    public void LoadStaticRejectsMismatchedBuild()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))) root = root.Parent!;
        var requested = Shared.Data.Build + 1;
        var error = Assert.Throws<InvalidDataException>(() => FittingSession.LoadStatic(requested, root.FullName));
        Assert.Contains($"Requested SDE build {requested}, but loaded build {Shared.Data.Build}.", error.Message);
        Assert.Contains("NENGINE_STATIC", error.Message);
    }
}
