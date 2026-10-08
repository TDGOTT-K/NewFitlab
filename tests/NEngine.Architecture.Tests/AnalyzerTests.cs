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
    [InlineData("int F(int[] x) => System.Linq.Enumerable.Count(x);", "NE0006")]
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

    [Theory]
    [InlineData("PhasePlanCompiler")]
    [InlineData("SampleKeyCompiler")]
    [InlineData("CombatAdmission")]
    public async Task ColdCopiesExemptOnlyTheExactCompileSymbol(string compiler)
    {
        Assert.Empty(await ColdProbe(compiler, "var copy = new List<int>().ToArray();"));
        foreach (var scope in new[] { "helper", "overload", "generic", "local", "lambda", "type", "namespace",
                     "assembly", "instance", "private", "return", "parameter", "runtime" })
            Assert.Contains(await ColdProbe(compiler, "var copy = new List<int>().ToArray();", scope),
                d => d.Id == "NE0005" && d.Severity == DiagnosticSeverity.Error);
        foreach (var (body, id) in new[] { ("try {} catch {}", "NE0001"),
                     ("foreach (var x in new Dictionary<int,int>()) {}", "NE0003"),
                     ("var status = \"active\" == System.String.Empty;", "NE0004") })
            Assert.Contains(await ColdProbe(compiler, body), d => d.Id == id);
        Assert.Contains(await ColdProbe(compiler, "", "field"), d => d.Id == "NE0002");
    }

    [Theory]
    [InlineData("var count = values.Count();")]
    [InlineData("var count = System.Linq.Enumerable.Count(values);")]
    [InlineData("var sequence = Range(0, 1);")]
    [InlineData("System.Func<IEnumerable<int>,int> count = System.Linq.Enumerable.Count;")]
    [InlineData("var count = E.Count(values);")]
    [InlineData("var sequence = from value in values where value > 0 select value;")]
    public async Task EnumerableExemptsOnlyPhaseCompileIncludingMethodReferences(string body)
    {
        Assert.Empty(await ColdProbe("PhasePlanCompiler", body));
        foreach (var compiler in new[] { "PhasePlanCompiler", "SampleKeyCompiler", "CombatAdmission" })
            foreach (var scope in new[] { "exact", "helper", "overload", "local", "lambda", "assembly", "runtime" })
            {
                if (compiler == "PhasePlanCompiler" && scope == "exact") continue;
                Assert.Contains(await ColdProbe(compiler, body, scope),
                    d => d.Id == "NE0006" && d.Severity == DiagnosticSeverity.Error);
            }
    }

    private static Task<ImmutableArray<Diagnostic>> ColdProbe(string compiler, string body, string scope = "exact")
    {
        var eve = compiler == "CombatAdmission";
        var assembly = eve ? "NEngine.Rules.Eve" : "NEngine.Kernel";
        var ns = assembly + (eve ? ".Combat.Admission" : ".Admission");
        var result = compiler == "PhasePlanCompiler" ? "PhasePlanResult"
            : compiler == "SampleKeyCompiler" ? "NEngine.Kernel.Determinism.CompiledSampleKey"
            : "CombatAdmissionResult";
        var parameter = compiler == "PhasePlanCompiler" ? "IReadOnlyList<PhaseSpec> input"
            : compiler == "SampleKeyCompiler" ? "IReadOnlyList<SampleField> input, string ordinalName"
            : "CombatScenario input";
        if (scope is "overload" or "parameter") parameter = "int input";
        if (scope == "return") result = "object";
        var name = scope == "helper" ? "Run" : "Compile";
        if (scope == "generic") name += "<T>";
        if (scope == "local") body = "void Local() { " + body + " } Local();";
        if (scope == "lambda") body = "System.Action action = () => { " + body + " }; action();";
        var visibility = scope == "private" ? "private" : "public";
        var modifier = scope == "instance" ? "" : "static";
        var source = "using " + ns + "; using System.Collections.Generic; "
            + "using System.Linq; using static System.Linq.Enumerable; "
            + "using E = System.Linq.Enumerable; namespace NEngine.Kernel.Determinism { "
            + "public class CompiledSampleKey {} } namespace " + ns + " { public class PhaseSpec {} "
            + "public class SampleField {} public class CombatScenario {} public class PhasePlanResult {} "
            + "public class CombatAdmissionResult {} } namespace "
            + (scope == "runtime" ? assembly + ".Runtime" : scope == "namespace" ? "Other" : ns)
            + " { public class " + (scope == "type" ? "Other" : compiler) + " { "
            + (scope == "field" ? "static int state; " : "") + visibility + " " + modifier + " " + result + " "
            + name + "(" + parameter + ") { var values = new int[0]; " + body + " return new(); } } }";
        return AnalyzeSource(source, scope == "assembly" ? "RuntimeProbe" : assembly);
    }

    private static Task<ImmutableArray<Diagnostic>> Analyze(string member) =>
        AnalyzeSource("using System.Collections.Generic; class C { " + member + " }", "Probe");

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeSource(string source, string assembly)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = paths.Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create(assembly, [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        return await compilation.WithAnalyzers([new HotPathAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}
