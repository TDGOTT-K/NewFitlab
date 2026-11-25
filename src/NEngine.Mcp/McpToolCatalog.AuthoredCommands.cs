using System.Text.Json.Nodes;

namespace NEngine.Mcp;

internal static partial class McpToolCatalog
{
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
        offset["description"] = "Finite, nonzero relative XYZ offset in metres.";
        var completion = Boolean();
        completion["default"] = false;
        completion["description"] = "Emit displacementCompleted when the displacement succeeds.";
        var displacement = Nullable(Required(["offset", "delayUs"],
            ("offset", offset), ("delayUs", delay.DeepClone()), ("reportCompletion", completion)));
        displacement["description"] = "Required payload for action=displaceAfter, a scenario-authored move.";

        var command = ReplayCommandSchema();
        command["allOf"] = new JsonArray(PulsePayloadPresence("radialPulse"), PulsePayloadPresence("radialPulseAfter"));
        command["properties"]!["radialPulse"] = pulse;
        command["properties"]!["radialPulseAfter"] = delayed;
        command["properties"]!["displacement"] = displacement;
        command["if"] = new JsonObject
        {
            ["properties"] = new JsonObject { ["action"] = new JsonObject { ["const"] = "displaceAfter" } },
        };
        command["then"] = new JsonObject
        {
            ["required"] = Strings("displacement"),
            ["properties"] = new JsonObject { ["displacement"] = new JsonObject { ["type"] = "object" } },
        };
        command["else"] = new JsonObject
        {
            ["properties"] = new JsonObject { ["displacement"] = new JsonObject { ["type"] = "null" } },
        };

        var ordinaryAction = new JsonObject { ["not"] = Enum("displaceAfter", "radialPulse", "radialPulseAfter") };
        var inactiveFields = new JsonObject();
        foreach (var field in new[] { "module", "target", "range", "quantity", "enabled", "chargeTypeId" })
            inactiveFields[field] = new JsonObject { ["type"] = "null" };
        command["anyOf"] = new JsonArray(
            new JsonObject { ["properties"] = new JsonObject { ["action"] = ordinaryAction } },
            new JsonObject { ["properties"] = inactiveFields });
        return command;
    }

    private static JsonObject PulsePayloadPresence(string action) => new()
    {
        ["if"] = new JsonObject
        {
            ["properties"] = new JsonObject { ["action"] = new JsonObject { ["const"] = action } },
        },
        ["then"] = new JsonObject
        {
            ["required"] = Strings(action),
            ["properties"] = new JsonObject { [action] = new JsonObject { ["type"] = "object" } },
        },
        ["else"] = new JsonObject
        {
            ["properties"] = new JsonObject { [action] = new JsonObject { ["type"] = "null" } },
        },
    };

    private static JsonObject AuthoredCommandsSchema(JsonObject item)
    {
        var commands = Array(item);
        commands["allOf"] = new JsonArray(
            AuthoredActionLimit("displaceAfter", 128), AuthoredActionLimit("radialPulseAfter", 2));
        return Nullable(commands);
    }

    private static JsonObject AuthoredActionLimit(string action, int maximum) => new()
    {
        ["contains"] = new JsonObject
        {
            ["required"] = Strings("command"),
            ["properties"] = new JsonObject
            {
                ["command"] = new JsonObject
                {
                    ["required"] = Strings("action"),
                    ["properties"] = new JsonObject { ["action"] = new JsonObject { ["const"] = action } },
                },
            },
        },
        ["minContains"] = 0,
        ["maxContains"] = maximum,
    };
}
