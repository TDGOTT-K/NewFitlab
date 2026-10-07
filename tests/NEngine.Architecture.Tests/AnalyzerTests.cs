using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NEngine.Analyzers;
using Xunit;

namespace NEngine.Architecture.Tests;

public sealed class AnalyzerTests
{
    [Theory]
    [InlineData("void F() { try {} catch {} }", "NE0001")]
    [InlineData("static int state;", "NE0002")]
    [InlineData("void F(Dictionary<int,int> d) { foreach(var p in d) {} }", "NE0003")]
    [InlineData("bool F(string x) => x == \"active\";", "NE0004")]
    [InlineData("int[] F(List<int> x) => x.ToArray();", "NE0005")]
    public async Task ForbiddenPatternsProduceErrors(string member, string expected)
    {
        var diagnostics = await Analyze(member);
        Assert.Contains(diagnostics, d => d.Id == expected && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public async Task DeterministicArrayLoopIsAllowed()
    {
        var diagnostics = await Analyze(
            "int F(int[] x) { var sum=0; for(var i=0;i<x.Length;i++) sum+=x[i]; return sum; }");
        Assert.Empty(diagnostics);
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string member)
    {
        var tree = CSharpSyntaxTree.ParseText("using System.Collections.Generic; class C { " + member + " }");
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = paths.Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create("Probe", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        return await compilation.WithAnalyzers([new HotPathAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}
