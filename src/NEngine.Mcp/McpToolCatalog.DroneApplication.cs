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
