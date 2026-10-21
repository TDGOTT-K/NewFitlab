using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace NEngine.Check;

internal static partial class CombatProvenance
{
    // Supporting audits are provenance prerequisites, never additional counted combat passes.
    internal static JsonElement ValidateWarpAudits(string root)
    {
        using var configs = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "tools/capture/combat/warp_travel_scenarios.json")));
        JsonElement local = default;
        foreach (var suffix in new[] { "local-endpoint", "cancel", "low-capacitor", "admission", "disruption-entry" })
        {
            var id = "warp-audit-" + suffix;
            var matches = configs.RootElement.EnumerateArray().Where(c => c.GetProperty("id").GetString() == id);
            if (matches.Count() != 1) throw new InvalidDataException("Warp capture config differs: " + id);
            var config = matches.Single();
            using var reference = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
                "cases/ref/legacy/warp-travel", id + ".json")));
            ValidateWarp(root, id, config, reference.RootElement);
            if (id == "warp-audit-local-endpoint") local = reference.RootElement.Clone();
        }
        return local;
    }

    internal static void ValidateWarp(string root, string id, JsonElement config, JsonElement reference)
    {
        using var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/legacy/combat-raw", id + ".json")));
        var retained = evidence.RootElement;
        var generator = reference.GetProperty("generator");
        ValidateBinding(root, id, generator, config, retained, "tools/capture/legacy-combat/WarpTravelCapture.cs");
        // The original capture fingerprint binds the actual DLL, not merely a well-shaped replacement hash.
        foreach (var field in retained.GetProperty("generator").EnumerateObject())
            if (Hash(field.Value) != Hash(generator.GetProperty(field.Name)))
                throw new InvalidDataException("Warp capture source differs: " + id);
        if (Hash(config) != Hash(retained.GetProperty("config"))
            || Hash(config) != Hash(reference.GetProperty("config")))
            throw new InvalidDataException("Warp capture input differs: " + id);
        using var compressed = File.OpenRead(Path.Combine(root, "cases/ref/legacy/warp-travel/raw", id + ".json.gz"));
        using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        var rawHash = Convert.ToHexStringLower(SHA256.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length)));
        if (rawHash != reference.GetProperty("rawSha256").GetString()
            || rawHash != retained.GetProperty("rawSha256").GetString())
            throw new InvalidDataException("Warp capture raw evidence differs: " + id);
        using var raw = JsonDocument.Parse(bytes.GetBuffer().AsMemory(0, (int)bytes.Length));
        var observation = raw.RootElement;
        var projected = ProjectWarp(observation);
        foreach (var field in projected.EnumerateObject())
            if (!JsonElement.DeepEquals(field.Value, reference.GetProperty(field.Name)))
                throw new InvalidDataException("Warp capture observation differs: " + id + "/" + field.Name);
        // Request/setup are retained in the hashed evidence; bind the command, policy and sample controls too.
        var request = retained.GetProperty("request");
        var setup = retained.GetProperty("setup");
        if (request.GetProperty("id").GetString() != id
            || Hash(request.GetProperty("warpEntry")) != Hash(config.GetProperty("warpEntry"))
            || Hash(setup.GetProperty("commands")) != Hash(config.GetProperty("commands"))
            || Hash(setup.GetProperty("observeAtUs")) != Hash(config.GetProperty("observeAtUs"))
            || !setup.GetProperty("warpTravelAudit").GetBoolean())
            throw new InvalidDataException("Warp capture setup differs: " + id);
    }

    private static JsonElement ProjectWarp(JsonElement raw) => JsonSerializer.SerializeToElement(new
    {
        scope = raw.GetProperty("scope"), policy = raw.GetProperty("policy"),
        snapshots = raw.GetProperty("snapshots").EnumerateArray().Select(frame => new
        {
            timeUs = frame.GetProperty("timeUs"),
            ships = frame.GetProperty("ships").EnumerateArray().Select(ship => Select(ship,
                "id", "position", "velocity", "capacitor", "spatialPresence")),
            preparation = frame.GetProperty("preparation"),
        }),
        events = raw.GetProperty("events").EnumerateArray().Where(e =>
            e.GetProperty("kind").GetString() is { } kind && (kind.StartsWith("Warp", StringComparison.Ordinal)
                || kind.StartsWith("Spatial", StringComparison.Ordinal) || kind.StartsWith("Command",
                    StringComparison.Ordinal))).Select(WarpEvent),
    });

    private static Dictionary<string, JsonElement> Select(JsonElement value, params string[] keys) =>
        keys.ToDictionary(key => key, value.GetProperty, StringComparer.Ordinal);

    private static Dictionary<string, JsonElement> WarpEvent(JsonElement value)
    {
        var result = Select(value, "sequence", "timeUs", "kind", "sourceId", "targetId", "entityId",
            "reason", "causeId");
        if (value.TryGetProperty("warpPayment", out var payment) && payment.ValueKind != JsonValueKind.Null)
            result["payment"] = JsonSerializer.SerializeToElement(Select(payment, "paid", "afterGJ", "budget"));
        if (value.TryGetProperty("spatialTrip", out var trip) && trip.ValueKind != JsonValueKind.Null)
        {
            var projected = Select(trip, "status", "departurePosition", "arrivalPosition", "arrivalUs");
            projected["travel"] = JsonSerializer.SerializeToElement(Select(trip.GetProperty("travel"),
                "parameters", "timing", "arriveAtUs", "ruleVersion"));
            result["trip"] = JsonSerializer.SerializeToElement(projected);
        }
        return result;
    }
}
