using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Encodings.Web;
using System.IO.Compression;

namespace NEngine.Check;

/// <summary>Verifies the captured input and raw frozen output, without trusting an engine-generated answer.</summary>
internal static partial class CombatProvenance
{
    public static void Validate(string file, string root, string id, JsonElement reference,
        string? evidenceFile = null)
    {
        using var scenario = JsonDocument.Parse(File.ReadAllText(file));
        using var evidence = ReadEvidence(root, id, evidenceFile);
        var generator = reference.GetProperty("generator");
        var raw = evidence.RootElement;
        ValidateBinding(root, id, generator, scenario.RootElement, raw, "tools/capture/legacy-combat/Program.cs");
        if (scenario.RootElement.TryGetProperty("captureFamily", out var family))
        {
            using var configs = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
                "tools/capture/combat/drone_orbit_scenarios.json")));
            var config = configs.RootElement.EnumerateArray().Single(c => c.GetProperty("id").GetString() == id);
            var setup = raw.GetProperty("setup");
            if (family.GetString() != "drone-return-orbit-v1"
                || config.GetProperty("captureFamily").GetString() != family.GetString()
                || Hash(config) != Hash(raw.GetProperty("config"))
                || scenario.RootElement.GetProperty("schemaVersion").GetInt32() != 21
                || setup.GetProperty("schemaVersion").GetInt32() != 21
                || setup.GetProperty("captureFamily").GetString() != family.GetString()
                || Hash(config.GetProperty("droneCommands")) != Hash(setup.GetProperty("droneCommands"))
                || Hash(config.GetProperty("droneGroups")) != Hash(setup.GetProperty("droneGroups"))
                || Hash(config.GetProperty("locks")) != Hash(setup.GetProperty("locks"))
                || Hash(config.GetProperty("observeAtUs")) != Hash(scenario.RootElement.GetProperty("observeAtUs")))
                throw new InvalidDataException("Return-and-orbit capture family differs: " + id);
        }
        if (Hash(scenario.RootElement.GetProperty("input")) != Hash(raw.GetProperty("capture").GetProperty("input"))
            || Hash(reference.GetProperty("stats")) != Hash(raw.GetProperty("capture").GetProperty("stats")))
            throw new InvalidDataException("Combat capture provenance differs: " + id);
        if (id is "combat-drone-carrier-deployed" or "combat-drone-carrier-returning"
            or "combat-drone-carrier-acquiring")
        {
            using var configs = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
                "tools/capture/combat/carrier_loss_scenarios.json")));
            var config = configs.RootElement.EnumerateArray().Single(c => c.GetProperty("id").GetString() == id);
            var setup = raw.GetProperty("setup");
            if (Hash(config) != Hash(raw.GetProperty("sourceConfig"))
                || scenario.RootElement.GetProperty("schemaVersion").GetInt32() != 21
                || setup.GetProperty("schemaVersion").GetInt32() != 21
                || Hash(config.GetProperty("droneCommands")) != Hash(setup.GetProperty("droneCommands"))
                || Hash(config.GetProperty("droneGroups")) != Hash(setup.GetProperty("droneGroups"))
                || Hash(config.GetProperty("commands")) != Hash(setup.GetProperty("commands"))
                || Hash(config.GetProperty("inactiveAbilities")) != Hash(setup.GetProperty("inactiveAbilities"))
                || Hash(config.GetProperty("locks")) != Hash(setup.GetProperty("locks"))
                || Hash(config.GetProperty("observeAtUs")) != Hash(scenario.RootElement.GetProperty("observeAtUs")))
                throw new InvalidDataException("Carrier-loss source config differs: " + id);
        }
    }

    internal static JsonDocument ReadEvidence(string root, string id, string? evidenceFile = null)
    {
        var path = evidenceFile ?? Path.Combine(root, "cases/ref/legacy/combat-raw", id + ".json");
        if (File.Exists(path)) return JsonDocument.Parse(File.ReadAllText(path));
        using var file = File.OpenRead(path + ".gz");
        using var stream = new GZipStream(file, CompressionMode.Decompress);
        return JsonDocument.Parse(stream);
    }

    private static void ValidateBinding(string root, string id, JsonElement generator,
        JsonElement scenario, JsonElement evidence, string adapter)
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "data", "source-lock.json")));
        if (Hash(scenario) != generator.GetProperty("scenarioSha256").GetString()
            || Hash(evidence) != generator.GetProperty("evidenceSha256").GetString()
            || generator.GetProperty("tool").GetString() != "legacy"
            || generator.GetProperty("version").GetString() != "53ac75391ce1673a2fb591e676a351d10ef51c26"
            || generator.GetProperty("data").GetString() != "3503375"
            || generator.GetProperty("adapter").GetString() != adapter
            || generator.GetProperty("coreDllSha256").GetString() is not { Length: 64 } dll
            || !dll.All(char.IsAsciiHexDigit)
            || generator.GetProperty("sourceSha256").GetString()
                != source.RootElement.GetProperty("sha256").GetString())
            throw new InvalidDataException("Combat capture provenance differs: " + id);
    }

    internal static string Hash(JsonElement element, bool formula = false)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        { Encoder = formula ? JavaScriptEncoder.UnsafeRelaxedJsonEscaping : JavaScriptEncoder.Default }))
            Write(writer, element);
        return Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
    }

    private static void Write(Utf8JsonWriter writer, JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var p in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(p.Name);
                Write(writer, p.Value);
            }
            writer.WriteEndObject();
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in element.EnumerateArray()) Write(writer, item);
            writer.WriteEndArray();
        }
        else element.WriteTo(writer);
    }
}
