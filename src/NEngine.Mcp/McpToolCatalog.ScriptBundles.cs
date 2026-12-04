using System.Text.Json.Nodes;

namespace NEngine.Mcp;

internal static partial class McpToolCatalog
{
    private static JsonObject BundleSchema()
    {
        // Match ScenarioScripts.ValidateBundle. Use a strict end assertion: $ can also match
        // before a final newline, which is part of the literal path in Host.
        const string end = @"(?![\s\S])";
        const string emptySegment = @"^/|//|/" + end;
        const string dotSegment = @"(^|/)\.{1,2}(/|" + end + ")";
        var path = NonemptyString();
        path["description"] = "Case-sensitive relative path with forward-slash separators. "
            + "No empty, dot, or dot-dot segments and no backslashes.";
        path["not"] = new JsonObject { ["pattern"] = @"\\|" + emptySegment + "|" + dotSegment };
        return new JsonObject
        {
            ["type"] = "object",
            ["required"] = Strings("main.js"),
            ["propertyNames"] = path,
            ["additionalProperties"] = String(),
        };
    }
}
