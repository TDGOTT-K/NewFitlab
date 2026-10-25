using System.Text.Json.Nodes;

namespace NEngine.Mcp;

internal static class McpToolCatalog
{
    private static readonly JsonObject[] tools =
    [
        Tool("fit.evaluate", "Evaluate a fit with fit-eval-v1.", FitSchema()),
        Tool("catalog.search", "Search published types by name, group, or category.", Shape(
            ("query", String()), ("prefix", Boolean()), ("groupId", IntegerOrNull()),
            ("categoryId", IntegerOrNull()), ("publishedOnly", Boolean()), ("offset", Integer()),
            ("limit", Integer(1, 500)))),
        Tool("catalog.type", "Read static type details by type ID.",
            Required(["typeId"], ("typeId", Integer()))),
        Tool("catalog.charges", "List compatible charges by module type.",
            Required(["moduleTypeId"], ("moduleTypeId", Integer()), ("publishedOnly", Boolean()),
                ("offset", Integer()), ("limit", Integer(1, 500)))),
        Tool("engine.info", "Read engine and static-data identity.", Shape()),
        Tool("scenario.open", "Admit and open a combat scenario.", ScenarioOpenSchema()),
        Tool("scenario.step", "Advance a scenario by up to the requested ticks.", Required(
            ["sessionId", "opId", "expectedRevision"], ("sessionId", String()), ("opId", Uuid()),
            ("expectedRevision", Integer()), ("ticks", Integer(1, 3600)), ("budgetMs", Integer(1)))),
        Tool("scenario.apply", "Queue a manual command or submit a script bundle.", ScenarioApplySchema()),
        Tool("scenario.observe", "Read an owner observation and committed Memory.", Required(
            ["sessionId", "owner"], ("sessionId", String()), ("owner", String()))),
        Tool("scenario.frames", "Read completed frames and records for a tick range.", Required(
            ["sessionId", "fromTick", "toTick"], ("sessionId", String()),
            ("fromTick", Integer()), ("toTick", Integer()))),
        Tool("scenario.cancel", "Request an active step to stop at a tick boundary.", SessionSchema()),
        Tool("scenario.export", "Export a combat replay to a path.", Required(
            ["sessionId", "path"], ("sessionId", String()), ("path", String()))),
        Tool("scenario.close", "Close a scenario and release its resources.", SessionSchema()),
    ];

    internal static JsonArray List()
    {
        var result = new JsonArray();
        foreach (var tool in tools) result.Add(tool.DeepClone());
        return result;
    }

    internal static bool Contains(string name)
        => tools.Any(tool => tool["name"]!.GetValue<string>() == name);

    private static JsonObject ScenarioOpenSchema()
    {
        var team = Required(["id", "name", "color"], ("id", String()), ("name", String()),
            ("color", String()));
        var ship = Required(["id", "team", "name", "fit"], ("id", String()), ("team", String()),
            ("name", String()), ("fit", FitSchema()));
        var command = Required(["tick", "owner", "command"], ("tick", Integer()),
            ("owner", String()), ("command", ReplayCommandSchema()));
        var bundle = BundleSchema();
        var scripts = new JsonObject { ["type"] = "object", ["additionalProperties"] = bundle };
        var stations = Array(Required(["id", "serviceDurationUs"], ("id", String()),
            ("serviceDurationUs", Integer(1, 3_600_000_000)), ("chargeTypeId", Integer(0)),
            ("initialQuantity", Integer(0))));
        stations["maxItems"] = 1;
        return Required(["seed", "durationSeconds", "teams", "ships"],
            ("seed", Integer(0)), ("durationSeconds", Integer(1, 3600)),
            ("ruleSetId", Nullable(String())), ("allowOfflineUnsupported", Boolean()),
            ("teams", Array(team)), ("ships", Array(ship)), ("commands", Nullable(Array(command))),
            ("scripts", Nullable(scripts)), ("setup", Nullable(String())), ("stations", Nullable(stations)));
    }

    private static JsonObject ScenarioApplySchema()
    {
        var result = Required(["sessionId", "opId", "expectedRevision", "owner"],
            ("sessionId", String()), ("opId", Uuid()), ("expectedRevision", Integer()),
            ("owner", String()), ("commands", Array(ReplayCommandSchema())), ("source", BundleSchema()));
        result["oneOf"] = new JsonArray(new JsonObject { ["required"] = Strings("commands") },
            new JsonObject { ["required"] = Strings("source") });
        return result;
    }

    private static JsonObject FitSchema()
    {
        var module = Required(["rack", "index", "typeId", "state"],
            ("rack", Enum("low", "med", "high", "rig", "sub")), ("index", Integer()),
            ("typeId", Integer(1)), ("state", Enum("offline", "online", "active", "overload")),
            ("chargeTypeId", IntegerOrNull()));
        var drone = Required(["index", "typeId", "count"], ("index", Integer()),
            ("typeId", Integer(1)), ("count", Integer()), ("active", Integer()));
        var skill = Required(["defaultLevel", "levels"], ("defaultLevel", Integer(0, 5)),
            ("levels", new JsonObject { ["type"] = "object", ["additionalProperties"] = Integer(0, 5) }));
        var cargoItem = Required(["typeId", "quantity"], ("typeId", Integer(1)), ("quantity", Integer(1)));
        return Required(["schemaVersion", "hullTypeId", "modules", "drones", "implants", "boosters", "skills"],
            ("schemaVersion", new JsonObject { ["const"] = "fit-eval-v1" }), ("hullTypeId", Integer(1)),
            ("modules", Array(module)), ("drones", Array(drone)), ("implants", Array(Integer(1))),
            ("boosters", Array(Integer(1))), ("skills", skill), ("cargo", Nullable(Array(cargoItem))),
            ("includeStatInfo", Boolean()));
    }

    private static JsonObject ReplayCommandSchema() => Required(["ship", "action"],
        ("ship", String()), ("action", String()), ("module", Nullable(String())),
        ("target", Nullable(String())), ("timeUs", Nullable(Integer())),
        ("range", Nullable(Number())), ("quantity", Nullable(Integer(1, 100_000_000))),
        ("enabled", Nullable(Boolean())));

    private static JsonObject BundleSchema()
        => new() { ["type"] = "object", ["required"] = Strings("main.js"), ["additionalProperties"] = String() };

    private static JsonObject SessionSchema() => Required(["sessionId"], ("sessionId", String()));

    private static JsonObject Shape(params (string Name, JsonNode Value)[] fields)
        => CreateShape([], fields);

    private static JsonObject Required(string[] required, params (string Name, JsonNode Value)[] fields)
        => CreateShape(required, fields);

    private static JsonObject CreateShape(string[] required, (string Name, JsonNode Value)[] fields)
    {
        var properties = new JsonObject();
        foreach (var (name, value) in fields) properties[name] = value;
        var result = new JsonObject
            { ["type"] = "object", ["properties"] = properties, ["additionalProperties"] = false };
        if (required.Length > 0) result["required"] = Strings(required);
        return result;
    }

    private static JsonObject Tool(string name, string description, JsonObject schema)
        => new() { ["name"] = name, ["description"] = description, ["inputSchema"] = schema };

    private static JsonObject String() => new() { ["type"] = "string" };
    private static JsonObject Uuid() => new() { ["type"] = "string", ["format"] = "uuid" };
    private static JsonObject Boolean() => new() { ["type"] = "boolean" };

    private static JsonObject Integer(long? minimum = null, long? maximum = null)
    {
        var result = new JsonObject { ["type"] = "integer" };
        if (minimum.HasValue) result["minimum"] = minimum.Value;
        if (maximum.HasValue) result["maximum"] = maximum.Value;
        return result;
    }

    private static JsonObject Number() => new() { ["type"] = "number" };

    private static JsonObject Enum(params string[] values)
        => new() { ["type"] = "string", ["enum"] = Strings(values) };

    private static JsonArray Strings(params string[] values)
    {
        var result = new JsonArray();
        foreach (var value in values) result.Add(value);
        return result;
    }

    private static JsonObject Nullable(JsonObject value) => new()
        { ["oneOf"] = new JsonArray(value, new JsonObject { ["type"] = "null" }) };

    private static JsonObject IntegerOrNull() => Nullable(Integer(1));
    private static JsonObject Array(JsonObject value) => new() { ["type"] = "array", ["items"] = value };
}
