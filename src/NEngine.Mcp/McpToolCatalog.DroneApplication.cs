using System.Text.Json.Nodes;
using NEngine.Host.Fitting;

namespace NEngine.Mcp;

internal static partial class McpToolCatalog
{
    private static JsonObject SentryApplicationSchema()
    {
        var target = Required(
            ["signatureRadiusMeters", "rangeMeters", "transverseSpeedMetersPerSecond", "radiusMeters"],
            ("signatureRadiusMeters", DroneScalar(true)), ("rangeMeters", DroneScalar()),
            ("transverseSpeedMetersPerSecond", DroneScalar()), ("radiusMeters", DroneScalar()));
        target["description"] = "Target measurements must be finite double-precision numbers.";
        return Required(["schemaVersion", "fit", "dronePath", "target"],
            ("schemaVersion", new JsonObject { ["const"] = SentryApplication.Version }),
            ("fit", FitSchema()), ("dronePath", DronePathSchema()), ("target", target));
    }

    private static JsonObject MobileDroneApplicationSchema()
    {
        var attacker = Required(["speedMetersPerSecond", "angleDegrees"],
            ("speedMetersPerSecond", DroneScalar()), ("angleDegrees", DroneAngle()));
        var target = Required(
            ["signatureRadiusMeters", "rangeMeters", "speedMetersPerSecond", "angleDegrees", "radiusMeters"],
            ("signatureRadiusMeters", DroneScalar(true)), ("rangeMeters", DroneScalar()),
            ("speedMetersPerSecond", DroneScalar()), ("angleDegrees", DroneAngle()), ("radiusMeters", DroneScalar()));
        const string finite = "Measurements must be finite double-precision numbers.";
        attacker["description"] = finite;
        target["description"] = finite;
        return Required(["schemaVersion", "fit", "dronePath", "graphMode", "attacker", "target"],
            ("schemaVersion", new JsonObject { ["const"] = MobileDroneApplication.Version }),
            ("fit", FitSchema()), ("dronePath", DronePathSchema()),
            ("graphMode", Enum("auto", "followAttacker", "followTarget")), ("attacker", attacker), ("target", target));
    }

    private static JsonObject DroneAngle()
    {
        var angle = DroneScalar();
        angle["maximum"] = 360;
        return angle;
    }

    private static JsonObject DronePathSchema()
        => new() { ["type"] = "string", ["pattern"] = "^drone:(0|[1-9][0-9]*)$" };

    // As for turrets, MCP validators cannot all represent double.MaxValue as a decimal.
    private static JsonObject DroneScalar(bool positive = false)
    {
        var number = Number();
        number[positive ? "exclusiveMinimum" : "minimum"] = 0;
        return number;
    }
}
