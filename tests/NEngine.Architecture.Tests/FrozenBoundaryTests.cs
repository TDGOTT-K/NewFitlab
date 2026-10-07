using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace NEngine.Architecture.Tests;

public sealed class FrozenBoundaryTests
{
    [Fact]
    public void PhaseSkeletonAnchorsMatchFrozenBoundarySourceAndRemainEvidenceOnly()
    {
        var path = Path.Combine(Repository.Root, "docs/contracts/phase-contract.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var contract = document.RootElement;
        Assert.Equal("d45e7547f6daba2a9d94707ac30d85b2e60b59c8", contract.GetProperty("source_commit").GetString());
        Assert.False(contract.GetProperty("runtime_registration_enabled").GetBoolean());
        var sourcePath = Path.Combine(Repository.Root, contract.GetProperty("source").GetString()!);
        Assert.Equal(contract.GetProperty("source_sha256").GetString(),
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sourcePath))).ToLowerInvariant());
        var token = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(sourcePath), cancellationToken: token);
        var method = tree.GetRoot(token).DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(m => m.Identifier.ValueText == "Boundary");
        var source = tree.GetText(token);
        var prior = -1;
        var priorName = "";
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var stage in contract.GetProperty("stages").EnumerateArray())
        {
            var line = stage.GetProperty("line").GetInt32() - 1;
            var name = stage.GetProperty("name").GetString()!;
            Assert.True(line > prior);
            Assert.True(names.Add(name));
            Assert.Equal(stage.GetProperty("anchor").GetString(), source.Lines[line].ToString().Trim());
            Assert.True(method.Span.Contains(source.Lines[line].Start));
            var after = stage.GetProperty("after").EnumerateArray().Select(x => x.GetString()).ToArray();
            if (prior < 0) Assert.Empty(after);
            else Assert.Equal(new[] { priorName }, after);
            prior = line;
            priorName = name;
        }
        Assert.Contains("initial-pulses", names);
        Assert.Contains("missile-arrivals", names);
        Assert.Contains("damage-batch", names);
        Assert.Contains("deaths", names);
        Assert.True(names.Count >= 20);
    }
}
