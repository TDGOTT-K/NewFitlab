using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;
using Xunit;

namespace NEngine.Architecture.Tests;

public sealed class JsonBoundaryTests
{
    [Fact]
    public void CompiledProductionAssembliesUseJsonOnlyAtSerializationBoundaries()
    {
        var output = new DirectoryInfo(AppContext.BaseDirectory);
        foreach (var project in Directory.GetFiles(Path.Combine(Repository.Root, "src"), "*.csproj",
                     SearchOption.AllDirectories))
        {
            var name = Path.GetFileNameWithoutExtension(project);
            var framework = XDocument.Load(project).Descendants("TargetFramework").SingleOrDefault()?.Value
                ?? output.Name;
            var assembly = Path.Combine(Path.GetDirectoryName(project)!, "bin", output.Parent!.Name,
                framework, name + ".dll");
            Assert.True(File.Exists(assembly), "Build the solution before checking JSON boundaries: " + assembly);
            using var stream = File.OpenRead(assembly);
            using var pe = new PEReader(stream);
            var metadata = pe.GetMetadataReader();
            if (name is "NEngine.Data" or "NEngine.Host" or "NEngine.Cli" or "NEngine.Mcp") continue;
            foreach (var handle in metadata.TypeReferences)
            {
                var type = metadata.GetTypeReference(handle);
                var ns = metadata.GetString(type.Namespace);
                Assert.False(ns == "System.Text.Json" || ns.StartsWith("System.Text.Json.", StringComparison.Ordinal),
                    name + " references " + ns + "." + metadata.GetString(type.Name));
            }
        }
    }
}
