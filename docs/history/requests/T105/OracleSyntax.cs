using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// SDK Roslyn syntax inventory: no legacy source text is printed.
internal static class OracleSyntax
{
    private static int Main(string[] args)
    {
        var calls = new List<object>();
        object? stacking = null;
        foreach (var path in Directory.GetFiles(args[0], "*.cs", SearchOption.AllDirectories)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            if (path.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj")) continue;
            var bytes = File.ReadAllBytes(path);
            var bom = bytes.AsSpan().StartsWith(new byte[] { 239, 187, 191 }) ? 3 : 0;
            var text = Encoding.UTF8.GetString(bytes, bom, bytes.Length - bom);
            var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview));
            if (tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
                throw new InvalidDataException("Invalid C# syntax: " + Path.GetFileName(path));
            var nodes = tree.GetRoot().DescendantNodes().ToArray();
            if (nodes.OfType<UsingDirectiveSyntax>().Any(u =>
                    u.Name?.ToString() is "System.Math" or "System.MathF" &&
                    (u.Alias is not null || u.StaticKeyword.IsKind(SyntaxKind.StaticKeyword))))
                throw new InvalidDataException("Math alias/static import requires explicit review.");
            if (nodes.OfType<BaseTypeDeclarationSyntax>().Any(t => t.Identifier.ValueText is "Math" or "MathF"))
                throw new InvalidDataException("Shadowed Math type requires explicit review.");
            var relative = Path.GetRelativePath(args[0], path).Replace('\\', '/');
            foreach (var member in nodes.OfType<MemberAccessExpressionSyntax>())
            {
                var receiver = member.Expression.ToString();
                if (receiver is not ("Math" or "System.Math" or "global::System.Math" or "MathF")) continue;
                var invocation = member.Parent as InvocationExpressionSyntax;
                calls.Add(new
                {
                    path = relative,
                    line = tree.GetLineSpan(member.Span).StartLinePosition.Line + 1,
                    method = member.Name.Identifier.ValueText,
                    receiver,
                    arity = invocation?.ArgumentList.Arguments.Count ?? -1,
                    start = bom + Encoding.UTF8.GetByteCount(text.AsSpan(0, member.SpanStart)),
                    length = Encoding.UTF8.GetByteCount(text.AsSpan(member.SpanStart, member.Span.Length)),
                });
            }
            if (relative != "Attributes.cs") continue;
            var method = nodes.OfType<MethodDeclarationSyntax>().Single(m => m.Identifier.Text == "StackingPenalty");
            var expression = method.DescendantNodes().OfType<ReturnStatementSyntax>().Single().Expression!;
            if (expression.ToString() != "Math.Exp(-Math.Pow(rank, 2) / 7.1289)")
                throw new InvalidDataException("Unexpected stacking penalty expression.");
            stacking = new
            {
                path = relative,
                line = tree.GetLineSpan(expression.Span).StartLinePosition.Line + 1,
                start = bom + Encoding.UTF8.GetByteCount(text.AsSpan(0, expression.SpanStart)),
                length = Encoding.UTF8.GetByteCount(text.AsSpan(expression.SpanStart, expression.Span.Length)),
            };
        }
        if (stacking is null) throw new InvalidDataException("Missing stacking penalty.");
        Console.WriteLine(JsonSerializer.Serialize(new { calls, stacking }));
        return 0;
    }
}
