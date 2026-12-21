using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace NEngine.Analyzers;

/// <summary>
/// Hot-path rules (AGENTS.md §1-2). Only runs in projects that set NEngineHotPath=true.
/// NE0001 no try/catch, NE0002 no mutable static fields, NE0003 no foreach over hash collections,
/// NE0004 no string equality against literals (use enums), NE0005 no ToArray/ToList copies,
/// NE0006 no loop bounded by a [WorldSized] member outside module construction or [ColdPath] code.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HotPathAnalyzer : DiagnosticAnalyzer
{
    private const string Category = "NEngine.HotPath";

    public static readonly DiagnosticDescriptor NoTryCatch = new(
        "NE0001", "try/catch is not allowed in hot-path code",
        "try/catch is not allowed here: expected failures are rule results, unexpected ones must crash",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoMutableStatic = new(
        "NE0002", "Mutable static field",
        "Static field '{0}' must be readonly (or const); state lives in kernel tables",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoHashIteration = new(
        "NE0003", "Iteration over a hash collection",
        "Iterating '{0}' has no defined order; iterate a sorted array instead",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoStringStatus = new(
        "NE0004", "String compared against a literal",
        "Comparing a string against a literal looks like stringly-typed state; use an enum",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoDefensiveCopy = new(
        "NE0005", "Defensive collection copy",
        "'{0}' copies a collection; compiled data is immutable and tables own state",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoWorldScan = new(
        "NE0006", "Boundary work scans the whole world",
        "Loop over world-sized '{0}' inside a boundary; touch only entities that have work (queue or buffer)",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(NoTryCatch, NoMutableStatic, NoHashIteration, NoStringStatus, NoDefensiveCopy,
            NoWorldScan);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            c => c.ReportDiagnostic(Diagnostic.Create(NoTryCatch,
                ((TryStatementSyntax)c.Node).TryKeyword.GetLocation())),
            SyntaxKind.TryStatement);
        context.RegisterSymbolAction(AnalyzeField, SymbolKind.Field);
        context.RegisterSyntaxNodeAction(AnalyzeForEach, SyntaxKind.ForEachStatement);
        context.RegisterSyntaxNodeAction(AnalyzeEquality, SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression);
        context.RegisterSyntaxNodeAction(AnalyzeStringSwitch, SyntaxKind.SwitchStatement);
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        context.RegisterSyntaxNodeAction(WorldScan.AnalyzeFor, SyntaxKind.ForStatement);
        context.RegisterSyntaxNodeAction(WorldScan.AnalyzeForEach, SyntaxKind.ForEachStatement);
    }

    private static void AnalyzeField(SymbolAnalysisContext c)
    {
        var field = (IFieldSymbol)c.Symbol;
        if (!field.IsStatic || field.IsConst || field.IsReadOnly || field.IsImplicitlyDeclared) return;
        c.ReportDiagnostic(Diagnostic.Create(NoMutableStatic, field.Locations[0], field.Name));
    }

    private static void AnalyzeForEach(SyntaxNodeAnalysisContext c)
    {
        var node = (ForEachStatementSyntax)c.Node;
        var type = c.SemanticModel.GetTypeInfo(node.Expression, c.CancellationToken).Type as INamedTypeSymbol;
        for (var t = type; t is not null; t = t.BaseType)
        {
            var name = t.OriginalDefinition.ToDisplayString();
            if (name is "System.Collections.Generic.Dictionary<TKey, TValue>"
                or "System.Collections.Generic.HashSet<T>"
                or "System.Collections.Concurrent.ConcurrentDictionary<TKey, TValue>"
                or "System.Collections.Generic.Dictionary<TKey, TValue>.KeyCollection"
                or "System.Collections.Generic.Dictionary<TKey, TValue>.ValueCollection")
            {
                c.ReportDiagnostic(Diagnostic.Create(NoHashIteration, node.Expression.GetLocation(), name));
                return;
            }
        }
    }

    private static void AnalyzeEquality(SyntaxNodeAnalysisContext c)
    {
        var node = (BinaryExpressionSyntax)c.Node;
        if (IsStringLiteral(node.Left) || IsStringLiteral(node.Right))
            c.ReportDiagnostic(Diagnostic.Create(NoStringStatus, node.GetLocation()));
    }

    private static void AnalyzeStringSwitch(SyntaxNodeAnalysisContext c)
    {
        var node = (SwitchStatementSyntax)c.Node;
        var type = c.SemanticModel.GetTypeInfo(node.Expression, c.CancellationToken).Type;
        if (type?.SpecialType == SpecialType.System_String)
            c.ReportDiagnostic(Diagnostic.Create(NoStringStatus, node.Expression.GetLocation()));
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext c)
    {
        var node = (InvocationExpressionSyntax)c.Node;
        if (node.Expression is not MemberAccessExpressionSyntax access) return;
        var name = access.Name.Identifier.ValueText;
        if (name is "ToArray" or "ToList" or "ToHashSet" or "ToDictionary")
            c.ReportDiagnostic(Diagnostic.Create(NoDefensiveCopy, access.Name.GetLocation(), name));
    }

    private static bool IsStringLiteral(ExpressionSyntax e) =>
        e is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression);
}
