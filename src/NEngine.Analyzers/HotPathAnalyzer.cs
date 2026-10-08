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
/// NE0006 no Enumerable outside the exact cold phase-plan compiler.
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

    public static readonly DiagnosticDescriptor NoEnumerable = new(
        "NE0006", "Enumerable is not allowed in hot-path code",
        "Enumerable is allowed only in PhasePlanCompiler.Compile; runtime code must use ordered loops",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(NoTryCatch, NoMutableStatic, NoHashIteration, NoStringStatus,
            NoDefensiveCopy, NoEnumerable);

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
        context.RegisterSyntaxNodeAction(AnalyzeEnumerable, SyntaxKind.IdentifierName, SyntaxKind.GenericName);
        context.RegisterSyntaxNodeAction(AnalyzeQuery, SyntaxKind.QueryExpression);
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
        var access = node.Expression as MemberAccessExpressionSyntax;
        var identifier = access?.Name ?? node.Expression as SimpleNameSyntax;
        if (identifier is null) return;
        var name = identifier.Identifier.ValueText;
        if (name is not ("ToArray" or "ToList" or "ToHashSet" or "ToDictionary")) return;
        if (IsColdCompile(c, "PhasePlanCompiler") || IsColdCompile(c, "SampleKeyCompiler")
            || IsColdCompile(c, "CombatAdmission")) return;
        c.ReportDiagnostic(Diagnostic.Create(NoDefensiveCopy, identifier.GetLocation(), name));
    }

    private static void AnalyzeEnumerable(SyntaxNodeAnalysisContext c)
    {
        if (c.Node.FirstAncestorOrSelf<UsingDirectiveSyntax>() is not null) return;
        var symbol = c.SemanticModel.GetSymbolInfo(c.Node, c.CancellationToken).Symbol;
        var type = symbol is IMethodSymbol method ? (method.ReducedFrom ?? method).ContainingType
            : symbol as INamedTypeSymbol;
        var enumerable = c.Compilation.GetTypeByMetadataName("System.Linq.Enumerable");
        if (enumerable is null || !SymbolEqualityComparer.Default.Equals(type, enumerable)
            || IsColdCompile(c, "PhasePlanCompiler")) return;
        c.ReportDiagnostic(Diagnostic.Create(NoEnumerable, c.Node.GetLocation()));
    }

    private static void AnalyzeQuery(SyntaxNodeAnalysisContext c)
    {
        if (IsColdCompile(c, "PhasePlanCompiler")) return;
        var enumerable = c.Compilation.GetTypeByMetadataName("System.Linq.Enumerable");
        if (enumerable is null) return;
        foreach (var node in c.Node.DescendantNodes())
        {
            var symbol = c.SemanticModel.GetSymbolInfo(node, c.CancellationToken).Symbol;
            if (node is QueryClauseSyntax clause)
            {
                var info = c.SemanticModel.GetQueryClauseInfo(clause, c.CancellationToken);
                symbol = info.OperationInfo.Symbol ?? info.CastInfo.Symbol ?? symbol;
            }
            if (symbol is not IMethodSymbol method || !SymbolEqualityComparer.Default.Equals(
                    (method.ReducedFrom ?? method).ContainingType, enumerable)) continue;
            c.ReportDiagnostic(Diagnostic.Create(NoEnumerable, c.Node.GetLocation()));
            return;
        }
    }

    private static bool IsColdCompile(SyntaxNodeAnalysisContext c, string compiler)
    {
        // Compare the direct enclosing method: local functions and lambdas do not inherit the exemption.
        var enclosing = c.SemanticModel.GetEnclosingSymbol(c.Node.SpanStart, c.CancellationToken);
        var assembly = compiler == "CombatAdmission" ? "NEngine.Rules.Eve" : "NEngine.Kernel";
        var ns = compiler == "CombatAdmission" ? "Combat.Admission" : "Admission";
        var type = c.Compilation.GetTypeByMetadataName(assembly + "." + ns + "." + compiler);
        if (type is null || type.ContainingAssembly.Name != assembly) return false;
        var result = compiler == "PhasePlanCompiler" ? "NEngine.Kernel.Admission.PhasePlanResult"
            : compiler == "SampleKeyCompiler" ? "NEngine.Kernel.Determinism.CompiledSampleKey"
            : "NEngine.Rules.Eve.Combat.Admission.CombatAdmissionResult";
        var parameter = compiler == "PhasePlanCompiler"
            ? "System.Collections.Generic.IReadOnlyList<NEngine.Kernel.Admission.PhaseSpec>"
            : compiler == "SampleKeyCompiler"
                ? "System.Collections.Generic.IReadOnlyList<NEngine.Kernel.Admission.SampleField>"
                : "NEngine.Rules.Eve.Combat.Admission.CombatScenario";
        foreach (var member in type.GetMembers("Compile"))
        {
            if (member is not IMethodSymbol method || !method.IsStatic || method.Arity != 0
                || method.DeclaredAccessibility != Accessibility.Public
                || method.ReturnType.ToDisplayString() != result
                || method.Parameters.Length != (compiler == "SampleKeyCompiler" ? 2 : 1)
                || method.Parameters[0].RefKind != RefKind.None
                || method.Parameters[0].Type.ToDisplayString() != parameter) continue;
            if (compiler == "SampleKeyCompiler" && (method.Parameters[1].RefKind != RefKind.None
                || method.Parameters[1].Type.SpecialType != SpecialType.System_String)) continue;
            if (SymbolEqualityComparer.Default.Equals(enclosing, method)) return true;
        }
        return false;
    }

    private static bool IsStringLiteral(ExpressionSyntax e) =>
        e is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression);
}
