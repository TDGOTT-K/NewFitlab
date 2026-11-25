using System.Text.Json.Nodes;

namespace NEngine.Mcp;

internal static partial class McpToolCatalog
{
    private static JsonObject ScenarioApplySchema()
    {
        var command = ReplayCommandSchema();
        command["properties"]!["ship"]!["minLength"] = 1;
        command["properties"]!["action"]!["minLength"] = 1;
        var result = Required(["sessionId", "opId", "expectedRevision", "owner"],
            ("sessionId", NonblankString()), ("opId", Uuid()), ("expectedRevision", Integer(0, long.MaxValue)),
            ("owner", String()), ("commands", Nullable(Array(command))),
            ("source", Nullable(BundleSchema())));
        result["properties"]!["owner"]!["minLength"] = 1;
        result["description"] = "Supply exactly one non-null payload. Omit the other payload or set it to null.";
        result["oneOf"] = new JsonArray(
            new JsonObject
            {
                ["required"] = Strings("commands"),
                ["properties"] = new JsonObject { ["commands"] = new JsonObject { ["type"] = "array" } },
            },
            new JsonObject
            {
                ["required"] = Strings("source"),
                ["properties"] = new JsonObject { ["source"] = new JsonObject { ["type"] = "object" } },
            });
        return result;
    }
}
