using System.Text.Json.Nodes;

namespace NEngine.Mcp;

internal static partial class McpToolCatalog
{
    private static JsonObject ScenarioOpenSchema()
    {
        const int maxDurationSeconds = 3600;
        var teamId = String();
        teamId["minLength"] = 1;
        var team = Required(["id", "name", "color"], ("id", teamId), ("name", String()),
            ("color", String()));
        var teams = Array(team);
        teams["minItems"] = 1;
        var shipId = String();
        shipId["minLength"] = 1;
        var shipTeam = String();
        shipTeam["minLength"] = 1;
        var ship = Required(["id", "team", "name", "fit"], ("id", shipId), ("team", shipTeam),
            ("name", String()), ("fit", FitSchema()));
        var ships = Array(ship);
        ships["minItems"] = 1;
        ships["maxItems"] = 100;
        var tick = Integer(1, maxDurationSeconds);
        tick["description"] = "Authored command tick. Must be at most the scenario's durationSeconds.";
        var commandOwner = String();
        commandOwner["minLength"] = 1;
        commandOwner["description"] = "Must exactly match a team ID in teams.";
        var command = Required(["tick", "owner", "command"], ("tick", tick),
            ("owner", commandOwner), ("command", AuthoredCommandSchema()));
        var scripts = new JsonObject
        {
            ["type"] = "object",
            ["maxProperties"] = 10,
            ["description"] = "Each script owner key must match a team ID in teams.",
            ["propertyNames"] = new JsonObject { ["minLength"] = 1 },
            ["additionalProperties"] = BundleSchema(),
        };
        var initialQuantity = Integer(0, 100_000_000);
        initialQuantity["description"] = "Starting ammunition is limited by fitted cargo capacity for the charge type.";
        var stationId = String();
        stationId["minLength"] = 1;
        var stations = Array(Required(["id", "serviceDurationUs"], ("id", stationId),
            ("serviceDurationUs", Integer(1, 3_600_000_000)), ("chargeTypeId", Integer(0, int.MaxValue)),
            ("initialQuantity", initialQuantity)));
        stations["maxItems"] = 1;
        var seed = Integer(0);
        seed["maximum"] = (decimal)ulong.MaxValue;
        var allowOfflineUnsupported = new JsonObject
        {
            ["type"] = "boolean",
            ["default"] = false,
            ["description"] = "Rejects effective unsupported combat effects by default. "
                + "Set to true to try taking affected modules offline.",
        };
        var ruleSet = String();
        ruleSet["pattern"] = "^sha256:[0-9a-f]{64}(?![\\s\\S])";
        var ruleSetId = Nullable(ruleSet);
        ruleSetId["description"] = "Omit or use null to select the active rule set. "
            + "A supplied ID must exactly match the active ID returned in manifest.ruleSetId.";
        var setup = Nullable(String());
        setup["description"] = "Optional one-shot JavaScript source. Runs before tick zero with the setup builder API"
            + " to collect initial state. Omit it, pass null, or pass an empty string to keep the opening defaults.";
        return Required(["seed", "durationSeconds", "teams", "ships"],
            ("seed", seed), ("durationSeconds", Integer(1, maxDurationSeconds)),
            ("ruleSetId", ruleSetId), ("allowOfflineUnsupported", allowOfflineUnsupported),
            ("teams", teams), ("ships", ships), ("commands", AuthoredCommandsSchema(command)),
            ("scripts", Nullable(scripts)), ("setup", setup), ("stations", Nullable(stations)),
            ("grids", ScenarioGridsSchema()));
    }
}
