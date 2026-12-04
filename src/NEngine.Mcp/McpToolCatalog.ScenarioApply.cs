using System.Text.Json.Nodes;

namespace NEngine.Mcp;

internal static partial class McpToolCatalog
{
    private static JsonObject ScenarioApplySchema()
    {
        var commands = Array(ReplayCommandSchema(manual: true));
        commands["type"] = Strings("array", "null");
        var source = BundleSchema();
        source["type"] = Strings("object", "null");
        var result = Required(["sessionId", "opId", "expectedRevision", "owner"],
            ("sessionId", NonblankString()), ("opId", Uuid()), ("expectedRevision", Integer(0, long.MaxValue)),
            ("owner", NonemptyString()), ("commands", commands), ("source", source));
        result["description"] = "Supply exactly one non-null payload. Omit the other payload or set it to null.";
        result["oneOf"] = new JsonArray(ActivePayload("commands", "array"), ActivePayload("source", "object"));
        return result;

        static JsonObject ActivePayload(string name, string type) => new()
        {
            ["required"] = Strings(name),
            ["properties"] = new JsonObject { [name] = new JsonObject { ["type"] = type } },
        };
    }
}
