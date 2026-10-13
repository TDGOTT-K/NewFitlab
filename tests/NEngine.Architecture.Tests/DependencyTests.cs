using System.Xml.Linq;
using Xunit;

namespace NEngine.Architecture.Tests;

public sealed class DependencyTests
{
    [Fact]
    public void ProjectsFollowDeclaredLayerDirectionAndAllAreInSolution()
    {
        var allowed = new Dictionary<string, string[]>
        {
            ["Kernel"] = ["Analyzers"], ["Data"] = [], ["Dogma"] = ["Kernel", "Data"], ["Analyzers"] = [],
            ["World"] = ["Kernel"],
            ["Rules.Eve"] = ["Kernel", "Dogma", "World", "Analyzers"],
            ["Rules.Sample"] = ["Kernel", "Analyzers"], ["Scripting"] = ["Kernel"],
            ["Host"] = ["Kernel", "Data", "Dogma", "World", "Rules.Eve", "Rules.Sample", "Scripting"],
            ["Cli"] = ["Host", "Mcp"], ["Mcp"] = ["Host"]
        };
        var solution = XDocument.Load(Path.Combine(Repository.Root, "NEngine.slnx"));
        var listed = solution.Descendants("Project").Select(e => e.Attribute("Path")!.Value).ToHashSet();
        foreach (var file in Directory.GetFiles(Path.Combine(Repository.Root, "src"), "*.csproj",
                     SearchOption.AllDirectories))
        {
            var name = Path.GetFileNameWithoutExtension(file)["NEngine.".Length..];
            Assert.True(allowed.ContainsKey(name), "unknown layer: " + name);
            Assert.Contains(Path.GetRelativePath(Repository.Root, file).Replace('\\', '/'), listed);
            var project = XDocument.Load(file);
            foreach (var reference in project.Descendants("ProjectReference"))
            {
                var fileName = Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value);
                var target = fileName["NEngine.".Length..];
                Assert.Contains(target, allowed[name]);
            }
            foreach (var friend in project.Descendants("InternalsVisibleTo"))
            {
                var target = friend.Attribute("Include")!.Value;
                var path = Assert.Single(listed, p => Path.GetFileNameWithoutExtension(p) == target);
                Assert.True(File.Exists(Path.Combine(Repository.Root, path)), "missing friend: " + target);
                if (path.StartsWith("src/", StringComparison.Ordinal))
                    Assert.Contains(name, allowed[target["NEngine.".Length..]]);
                else
                    Assert.Contains(XDocument.Load(Path.Combine(Repository.Root, path))
                        .Descendants("ProjectReference"), r =>
                            Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value) == "NEngine." + name);
            }
        }
        Assert.Equal(allowed.Count, Directory.GetFiles(Path.Combine(Repository.Root, "src"), "*.csproj",
            SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void OrdinaryProjectsCannotDisableWarningsOrHotPathAnalyzers()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(Repository.Root, "src"), "*.csproj",
                     SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file) == "NEngine.Analyzers.csproj") continue;
            var project = XDocument.Load(file);
            Assert.Empty(project.Descendants("NoWarn"));
            Assert.Empty(project.Descendants("WarningsNotAsErrors"));
            Assert.DoesNotContain(project.Descendants("TreatWarningsAsErrors"), e => e.Value != "true");
            if (file.Contains("NEngine.Kernel") || file.Contains("NEngine.Rules."))
                Assert.Contains(project.Descendants("NEngineHotPath"), e => e.Value == "true");
        }
    }
}
