using System.Text.Json.Nodes;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Mcp;

internal static partial class McpToolCatalog
{
    private static JsonObject AuthoredCommandsSchema(JsonObject item)
    {
        var commands = Array(item);
        commands["description"] = "Each authored action limit applies independently across the scenario.";
        commands["allOf"] = new JsonArray(
            AuthoredActionLimit("displaceAfter", CombatAdmission.ScenarioDisplacementLimit),
            AuthoredActionLimit("radialPulseAfter", CombatAdmission.ScenarioDelayedPulseLimit));
        return Nullable(commands);
    }

    private static JsonObject AuthoredActionLimit(string action, int maximum) => new()
    {
        ["description"] = $"At most {maximum} authored {action} commands.",
        ["contains"] = new JsonObject
        {
            ["required"] = Strings("command"),
            ["properties"] = new JsonObject
            {
                ["command"] = new JsonObject
                {
                    ["required"] = Strings("action"),
                    ["properties"] = new JsonObject
                    {
                        ["action"] = new JsonObject { ["const"] = action },
                    },
                },
            },
        },
        ["minContains"] = 0,
        ["maxContains"] = maximum,
    };

    private static JsonObject AuthoredCommandSchema()
    {
        var radius = Number();
        radius["exclusiveMinimum"] = 0;
        radius["description"] = "Finite inclusive radius in metres, centred on the source at command time.";
        var damage = Number();
        damage["exclusiveMinimum"] = 0;
        damage["description"] = "Raw hitpoints in the selected damage channel, subject to the Host admission limit.";
        var channel = Enum("thermal", "em", "explosive", "kinetic");
        channel["default"] = "thermal";
        var pulse = Nullable(Required(["radiusMetres", "thermalDamage"],
            ("radiusMetres", radius), ("thermalDamage", damage), ("damageChannel", channel)));
        pulse["description"] = "Required payload for action=radialPulse, an immediate scenario-authored pulse.";

        var delayedRadius = radius.DeepClone();
        delayedRadius["description"] = "Finite inclusive radius in metres around the fixed center.";
        var center = WorldPointSchema();
        center["description"] = "Fixed world-space point with finite coordinates in metres.";
        var delay = Integer(1, long.MaxValue);
        delay["description"] = "Delay from the authored command time in microseconds.";
        var report = Boolean();
        report["default"] = false;
        report["description"] = "Emit radialPulseResolved at the deadline, even when the pulse hits nothing.";
        var delayed = Nullable(Required(["center", "delayUs", "radiusMetres", "thermalDamage"],
            ("center", center), ("delayUs", delay), ("radiusMetres", delayedRadius),
            ("thermalDamage", damage.DeepClone()), ("damageChannel", channel.DeepClone()),
            ("reportResolution", report)));
        delayed["description"] = "Required payload for action=radialPulseAfter, a delayed scenario-authored pulse.";

        var offset = WorldPointSchema();
        offset["not"] = new JsonObject { ["const"] = new JsonObject { ["x"] = 0, ["y"] = 0, ["z"] = 0 } };
        offset["description"] = "Finite, nonzero relative XYZ offset in metres.";
        var completion = Boolean();
        completion["default"] = false;
        completion["description"] = "Emit displacementCompleted when the displacement succeeds.";
        var displacement = Nullable(Required(["offset", "delayUs"],
            ("offset", offset), ("delayUs", delay.DeepClone()), ("reportCompletion", completion)));
        displacement["description"] = "Required payload for action=displaceAfter, a scenario-authored move.";

        var command = ReplayCommandSchema();
        command["properties"]!["radialPulse"] = pulse;
        command["properties"]!["radialPulseAfter"] = delayed;
        command["properties"]!["displacement"] = displacement;
        command["if"] = AuthoredOnlyAction();
        command["then"] = AuthoredNullFields();
        command["allOf"] = new JsonArray(
            AuthoredPayloadPresence("radialPulse", "radialPulse"),
            AuthoredPayloadPresence("radialPulseAfter", "radialPulseAfter"),
            AuthoredPayloadPresence("displaceAfter", "displacement"));
        return command;
    }

    private static JsonObject AuthoredPayloadPresence(string action, string payload) => new()
    {
        ["if"] = new JsonObject
        {
            ["required"] = Strings("action"),
            ["properties"] = new JsonObject
            {
                ["action"] = new JsonObject { ["const"] = action },
            },
        },
        ["then"] = new JsonObject
        {
            ["required"] = Strings(payload),
            ["properties"] = PayloadType(payload, "object"),
        },
        ["else"] = new JsonObject { ["properties"] = PayloadType(payload, "null") },
    };

    private static JsonObject PayloadType(string payload, string type) =>
        new() { [payload] = new JsonObject { ["type"] = type } };

    private static JsonObject AuthoredOnlyAction() => new()
    {
        ["required"] = Strings("action"),
        ["properties"] = new JsonObject
        {
            ["action"] = Enum("displaceAfter", "radialPulse", "radialPulseAfter"),
        },
    };

    private static JsonObject AuthoredNullFields() => new()
    {
        ["description"] = "Displacement and pulse actions require these fields to be omitted or null.",
        ["properties"] = new JsonObject
        {
            ["module"] = new JsonObject { ["type"] = "null" },
            ["target"] = new JsonObject { ["type"] = "null" },
            ["range"] = new JsonObject { ["type"] = "null" },
            ["quantity"] = new JsonObject { ["type"] = "null" },
            ["enabled"] = new JsonObject { ["type"] = "null" },
            ["chargeTypeId"] = new JsonObject { ["type"] = "null" },
        },
    };
}
