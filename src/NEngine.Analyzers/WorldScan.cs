using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace NEngine.Analyzers;

/// <summary>
/// NE0006. A boundary must cost O(work in it), not O(world). A loop whose condition or collection references a
/// member marked <c>[WorldSized]</c> is reported unless it sits in a constructor, in Initialize or Bind (module
/// construction), or in a member marked <c>[ColdPath]</c>. Matching is by attribute name so the analyzer needs
/// no reference to the kernel.
/// </summary>
internal static class WorldScan
{
    private const string WorldSized = "WorldSizedAttribute";
    private const string ColdPath = "ColdPathAttribute";

    public static void AnalyzeFor(SyntaxNodeAnalysisContext c)
    {
        var loop = (ForStatementSyntax)c.Node;
        if (loop.Condition is { } condition) Report(c, condition);
    }

    public static void AnalyzeForEach(SyntaxNodeAnalysisContext c) =>
        Report(c, ((ForEachStatementSyntax)c.Node).Expression);

    private static void Report(SyntaxNodeAnalysisContext c, ExpressionSyntax bound)
    {
        if (Exempt(c)) return;
        foreach (var node in bound.DescendantNodesAndSelf())
        {
            if (node is not (IdentifierNameSyntax or MemberAccessExpressionSyntax)) continue;
            var symbol = c.SemanticModel.GetSymbolInfo(node, c.CancellationToken).Symbol;
            if (symbol is null || !Marked(symbol, WorldSized)) continue;
            c.ReportDiagnostic(Diagnostic.Create(HotPathAnalyzer.NoWorldScan, bound.GetLocation(), symbol.Name));
            return;
        }
    }

    private static bool Exempt(SyntaxNodeAnalysisContext c)
    {
        var member = c.ContainingSymbol;
        for (var s = member; s is not null; s = s.ContainingSymbol)
        {
            if (s is IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor }) return true;
            if (s is IMethodSymbol { Name: "Initialize" or "Bind" }) return true;
            if (Marked(s, ColdPath)) return true;
            if (s is IMethodSymbol { AssociatedSymbol: { } property } && Marked(property, ColdPath)) return true;
            if (s is INamedTypeSymbol) return false;
        }
        return false;
    }

    private static bool Marked(ISymbol symbol, string attribute)
    {
        foreach (var data in symbol.GetAttributes())
            if (data.AttributeClass?.Name == attribute) return true;
        return false;
    }
}
