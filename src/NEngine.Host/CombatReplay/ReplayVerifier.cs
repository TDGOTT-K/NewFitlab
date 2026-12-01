using System.IO.Compression;
using System.Text;
using System.Text.Json;
using NEngine.Data;
using NEngine.Host.Fitting;

namespace NEngine.Host.CombatReplay;

public sealed record ReplayVerification(bool Valid, string Code, string Tick, string Path);

/// <summary>Streaming validation and deterministic replay. Recorded scripts are never executed.</summary>
public static class ReplayVerifier
{
    public static ReplayVerification Verify(StaticData data, string path)
    {
        var location = "header";
        var jsonPath = "header";
        try
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, new UTF8Encoding(false, true));
            var header = Read(reader, "header");
            Fields(header, "header", "type", "manifest", "ruleSet", "input", "initialState", "bundles");
            Match("header", header.GetProperty("type"), "header.type");
            var manifest = header.GetProperty("manifest");
            Match(FitEvalContract.EngineVersion, manifest.GetProperty("engineVersion"),
                "header.manifest.engineVersion", "VERSION_MISMATCH");
            Match(data.Build, manifest.GetProperty("dataBuild"), "header.manifest.dataBuild", "VERSION_MISMATCH");
            var rules = ReplayRuleSet.Load(data, header.GetProperty("ruleSet"),
                manifest.GetProperty("ruleSetId").GetString()!);
            jsonPath = "header.input";
            AdmissionJson(header.GetProperty("input"), jsonPath);
            if (header.GetProperty("input").TryGetProperty("setup", out _)) Fail("header.input.setup");
            var input = header.GetProperty("input").Deserialize<ScenarioInput>(FitEvalContract.Json)!;
            var authoredCommands = (input.Commands ?? [])
                .Where(c => ScenarioAuthoredCommands.AuthoredOnly(c.Command.Action))
                .OrderBy(c => c.Owner, StringComparer.Ordinal).ToLookup(c => c.Tick, c => (c.Owner, c.Command));
            if (input.RuleSetId is not null && input.RuleSetId != rules.Id)
                throw new ScenarioFault("VERSION_MISMATCH", "header.input.ruleSetId");
            var initialBundles = ScenarioScripts.Bundles(input);
            var bundleHashes = ValidateBundles(header.GetProperty("bundles"), initialBundles);
            jsonPath = "header.initialState";
            AdmissionJson(header.GetProperty("initialState"), jsonPath);
            var initial = header.GetProperty("initialState").Deserialize<ReplayInitialState>(FitEvalContract.Json)!;
            var sourceHash = manifest.GetProperty("setupSourceHash").GetString();
            if (sourceHash is not null && (sourceHash.Length != 64
                || sourceHash.Any(c => c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))))
                Fail("header.manifest.setupSourceHash");
            // Re-admit recorded state without executing setup or scheduled commands.
            var session = CombatReplaySession.FromInitialState(data, input, initial, sourceHash, rules);
            Match(session.InitialState, header.GetProperty("initialState"), "header.initialState");
            MatchManifest(session.Manifest, manifest);
            var structure = new ReplayStructure(session.Manifest);
            var frame = session.InitialFrame;
            var recordBytes = ReplayJson.Size(header)
                + ReplayJson.Size(new { type = "tick", tick = 0, frame,
                    record = (object?)null })
                + ReplayJson.Size(new { type = "footer", ticks = 3600,
                    finalHash = new string('f', 64), completed = false });
            var tick = 0;
            long sequence = 0;
            var memory = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var owner in input.Scripts?.Keys ?? []) memory.Add(owner, "{}");
            JsonElement? pending = null;
            while (true)
            {
                location = tick.ToString(System.Globalization.CultureInfo.InvariantCulture);
                jsonPath = "tick";
                var line = pending ?? Read(reader, "tick");
                pending = null;
                Fields(line, "tick", "type", "tick", "frame", "record");
                Match("tick", line.GetProperty("type"), "type");
                Match(tick, line.GetProperty("tick"), "tick");
                IReadOnlyList<RecordedCommand> commands = [];
                if (tick == 0) Match<object?>(null, line.GetProperty("record"), "record");
                else
                {
                    jsonPath = "record";
                    var recorded = line.GetProperty("record");
                    Fields(recorded, "record", "tick", "commands", "scripts", "scriptReplaced");
                    foreach (var key in new[] { "commands", "scripts", "scriptReplaced" })
                        if (recorded.GetProperty(key).ValueKind != JsonValueKind.Array) Fail("record." + key);
                    CheckReplacements(recorded.GetProperty("scriptReplaced"), input, bundleHashes);
                    UpdateMemory(recorded.GetProperty("scripts"), input, memory);
                    AdmissionJson(recorded.GetProperty("commands"), "record.commands");
                    var record = line.GetProperty("record").Deserialize<TickRecord>(FitEvalContract.Json)!;
                    if (record.Tick != tick) Fail("record.tick");
                    commands = record.Commands;
                    CheckCommands(commands, input, ref sequence);
                    var recordedAuthored = commands
                        .Where(c => c.Source == "input" && ScenarioAuthoredCommands.AuthoredOnly(c.Command.Action))
                        .Select(c => (c.Owner, c.Command));
                    if (!recordedAuthored.SequenceEqual(authoredCommands[tick]))
                        Fail("record.commands");
                    frame = session.ReplayRecordedTick(tick, commands);
                }
                var recordedFrame = line.GetProperty("frame");
                structure.Check(recordedFrame, tick);
                Match(frame.Hash, recordedFrame.GetProperty("hash"), "frame.hash");
                Match(frame, recordedFrame, "frame");
                if (tick > 0) recordBytes += ReplayJson.Size(line);
                if (tick > 0 && tick % 300 == 0)
                {
                    jsonPath = "checkpoint";
                    var checkpoint = Read(reader, "checkpoint");
                    Match(new { type = "checkpoint", tick, memory }, checkpoint, "checkpoint");
                    recordBytes += ReplayJson.Size(checkpoint);
                }
                location = (tick + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                jsonPath = "tick";
                var next = PeekType(reader, out var nextLine);
                if (next == "footer")
                {
                    location = tick.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    jsonPath = "footer";
                    Match(new { type = "footer", ticks = tick, finalHash = frame.Hash,
                        completed = tick == input.DurationSeconds }, nextLine, "footer");
                    if (reader.ReadLine() is not null) Fail("footer.trailingLine");
                    return new(true, "OK", location, "");
                }
                if (tick >= input.DurationSeconds || recordBytes >= rules.RecordBudgetBytes)
                {
                    location = tick.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    Fail("footer");
                }
                // Keep only a single lookahead line; gzip is consumed once in tick order.
                pending = nextLine;
                tick++;
            }
        }
        catch (ScenarioFault e)
        {
            // Admission paths use input item identities; replay errors always identify a JSON location.
            var faultPath = location == "header" && !e.Path.StartsWith("header", StringComparison.Ordinal)
                ? e.Path.StartsWith("initialState", StringComparison.Ordinal) ? "header." + e.Path
                    : jsonPath
                : e.Path;
            return new(false, e.Code, location, faultPath);
        }
        catch (JsonException e)
        {
            return new(false, "INVALID_REPLAY", location, jsonPath + (e.Path?.TrimStart('$') ?? ""));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or DecoderFallbackException
            or UnauthorizedAccessException
            or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
        {
            return new(false, "INVALID_REPLAY", location, jsonPath);
        }
    }

    private static JsonElement Read(StreamReader reader, string path)
    {
        var text = reader.ReadLine();
        if (text is null) throw new ScenarioFault("INVALID_REPLAY", path);
        using var document = JsonDocument.Parse(text);
        RejectDuplicates(document.RootElement, path);
        return document.RootElement.Clone();
    }

    private static string? PeekType(StreamReader reader, out JsonElement line)
    {
        line = Read(reader, "tick");
        return line.GetProperty("type").GetString();
    }

    private static HashSet<string> ValidateBundles(JsonElement element,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> initial)
    {
        if (element.ValueKind != JsonValueKind.Object) Fail("header.bundles");
        var hashes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var path = "header.bundles." + property.Name;
            if (!hashes.Add(property.Name) || !property.Name.StartsWith("sha256:", StringComparison.Ordinal))
                Fail(path);
            Dictionary<string, string>? bundle;
            try { bundle = property.Value.Deserialize<Dictionary<string, string>>(FitEvalContract.Json); }
            catch (JsonException) { Fail(path); return hashes; }
            if (bundle is null) { Fail(path); return hashes; }
            ScenarioScripts.ValidateBundle(bundle, path, "INVALID_REPLAY");
            if (ReplayJson.Hash(bundle) != property.Name) Fail(path);
        }
        foreach (var (hash, bundle) in initial)
        {
            if (!element.TryGetProperty(hash, out var actual)) Fail("header.bundles." + hash);
            Match(bundle, actual, "header.bundles." + hash);
        }
        return hashes;
    }

    private static void CheckReplacements(JsonElement replacements, ScenarioInput input,
        HashSet<string> bundleHashes)
    {
        var index = 0;
        foreach (var value in replacements.EnumerateArray())
        {
            var path = "record.scriptReplaced[" + index++ + "]";
            Fields(value, path, "owner", "bundleHash");
            var replacement = value.Deserialize<ScriptReplacement>(FitEvalContract.Json)!;
            if (!input.Teams.Any(t => t.Id == replacement.Owner))
                Fail(path + ".owner");
            if (!bundleHashes.Contains(replacement.BundleHash)) Fail(path + ".bundleHash");
        }
    }

    private static void CheckCommands(IReadOnlyList<RecordedCommand> commands, ScenarioInput input, ref long seq)
    {
        string? owner = null;
        for (var i = 0; i < commands.Count; i++)
        {
            var command = commands[i];
            var path = "record.commands[" + i + "]";
            if (command.CommandSeq != seq++) Fail(path + ".commandSeq");
            if (command.Order != i) Fail(path + ".order");
            if (command.Source is not ("input" or "manual" or "script")) Fail(path + ".source");
            if (!input.Teams.Any(t => t.Id == command.Owner)
                || owner is not null && string.CompareOrdinal(owner, command.Owner) > 0) Fail(path + ".owner");
            owner = command.Owner;
        }
    }

    private static void Fields(JsonElement element, string path, params string[] fields)
    {
        if (element.ValueKind != JsonValueKind.Object) Fail(path);
        foreach (var field in fields) if (!element.TryGetProperty(field, out _)) Fail(path + "." + field);
        foreach (var property in element.EnumerateObject())
            if (!fields.Contains(property.Name, StringComparer.Ordinal)) Fail(path + "." + property.Name);
    }

    private static void UpdateMemory(JsonElement scripts, ScenarioInput input, Dictionary<string, string> memory)
    {
        var owners = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var script in scripts.EnumerateArray())
        {
            var path = "record.scripts[" + index++ + "]";
            var owner = script.GetProperty("owner").GetString()!;
            if (!input.Teams.Any(t => t.Id == owner) || !owners.Add(owner)) Fail(path + ".owner");
            var change = script.GetProperty("memory");
            switch (change.GetProperty("op").GetString())
            {
                case "set":
                    var value = change.GetProperty("value").GetString();
                    if (value is null || Encoding.UTF8.GetByteCount(value) > 2 * 1024 * 1024)
                        Fail(path + ".memory.value");
                    memory[owner] = value!;
                    break;
                case "keep": break;
                default: Fail(path + ".memory.op"); break;
            }
        }
    }

    private static void RejectDuplicates(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                var child = path + "." + property.Name;
                if (!seen.Add(property.Name)) Fail(child);
                RejectDuplicates(property.Value, child);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            var i = 0;
            foreach (var value in element.EnumerateArray()) RejectDuplicates(value, path + "[" + i++ + "]");
        }
    }

    // Nullable annotations do not cover collection elements during System.Text.Json deserialization.
    // These typed admission collections have no nullable items; diagnostic payloads remain unrestricted.
    private static void AdmissionJson(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Null) Fail(path);
        if (element.ValueKind == JsonValueKind.Array)
        {
            var i = 0;
            foreach (var item in element.EnumerateArray()) AdmissionJson(item, path + "[" + i++ + "]");
        }
        else if (element.ValueKind == JsonValueKind.Object)
            foreach (var property in element.EnumerateObject())
                if (property.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
                    AdmissionJson(property.Value, path + "." + property.Name);
    }

    private static void MatchManifest(ReplayManifest expected, JsonElement actual)
    {
        const string path = "header.manifest";
        // Scalar canonicalization can collapse distinct UInt64 seeds.
        if (!actual.TryGetProperty("seed", out var seed) || seed.ValueKind != JsonValueKind.Number
            || !seed.TryGetUInt64(out var value) || value != expected.Seed)
            throw new ScenarioFault("REPLAY_MISMATCH", path + ".seed");

        Match(expected, actual, path);
    }

    private static void Match<T>(T expected, JsonElement actual, string path, string code = "REPLAY_MISMATCH")
    {
        if (ReplayComparison.Difference(ReplayComparison.Element(expected), actual, path) is { } difference)
            throw new ScenarioFault(code, difference);
    }

    private static void Fail(string path) => throw new ScenarioFault("INVALID_REPLAY", path);
}
