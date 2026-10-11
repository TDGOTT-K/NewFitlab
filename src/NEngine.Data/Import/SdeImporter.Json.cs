using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace NEngine.Data.Import;

public static partial class SdeImporter
{
    private static IEnumerable<JsonElement> Rows(ZipArchive zip, string table)
    {
        var entry = zip.Entries.SingleOrDefault(e => e.Name == table + ".jsonl")
            ?? throw new InvalidDataException($"SDE zip has no {table}.jsonl.");
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0) continue;
            using var doc = JsonDocument.Parse(line);
            yield return doc.RootElement.Clone();
        }
    }

    private static int Id(JsonElement r) => r.GetProperty("_key").GetInt32();
    private static bool Bool(JsonElement r, string name) => r.TryGetProperty(name, out var v) && v.GetBoolean();
    private static double Double(JsonElement r, string name) => r.TryGetProperty(name, out var v) ? v.GetDouble() : 0;
    private static int Int(JsonElement r, string name) => r.TryGetProperty(name, out var v) ? v.GetInt32() : -1;

    /// <summary>Localized SDE names are objects keyed by language; plain strings are passed through.</summary>
    private static string English(JsonElement r, string name)
    {
        var v = r.GetProperty(name);
        return v.ValueKind == JsonValueKind.String ? v.GetString()! : v.GetProperty("en").GetString()!;
    }

    private static void AddLocalized(JsonElement r, string field, SdeNameKind kind,
        NameBuffer names, List<LocalizedNameRow> rows)
    {
        if (!r.TryGetProperty(field, out var text)) return;
        foreach (var language in Enum.GetValues<SdeLanguage>())
        {
            var key = language.ToString().ToLowerInvariant();
            if (!text.TryGetProperty(key, out var value)) continue;
            var (start, length) = names.Add(value.GetString()!);
            rows.Add(new(kind, Id(r), language, start, length));
        }
    }

    private static Modifier ParseModifier(int effectId, JsonElement m)
    {
        var func = m.GetProperty("func").GetString() switch
        {
            "ItemModifier" => ModifierFunc.ItemModifier,
            "LocationModifier" => ModifierFunc.LocationModifier,
            "LocationGroupModifier" => ModifierFunc.LocationGroupModifier,
            "LocationRequiredSkillModifier" => ModifierFunc.LocationRequiredSkillModifier,
            "OwnerRequiredSkillModifier" => ModifierFunc.OwnerRequiredSkillModifier,
            "EffectStopper" => ModifierFunc.EffectStopper,
            var other => throw Bad("dogmaEffects", effectId, "unknown modifier func " + other),
        };
        var domain = m.GetProperty("domain").GetString() switch
        {
            "shipID" => ModifierDomain.Ship,
            "charID" => ModifierDomain.Char,
            "itemID" => ModifierDomain.Item,
            "otherID" => ModifierDomain.Other,
            "targetID" or "target" => ModifierDomain.Target,
            "structureID" => ModifierDomain.Structure,
            var other => throw Bad("dogmaEffects", effectId, "unknown modifier domain " + other),
        };
        var filter = func switch
        {
            ModifierFunc.LocationGroupModifier => m.GetProperty("groupID").GetInt32(),
            ModifierFunc.LocationRequiredSkillModifier or ModifierFunc.OwnerRequiredSkillModifier
                => m.GetProperty("skillTypeID").GetInt32(),
            ModifierFunc.EffectStopper => m.GetProperty("effectID").GetInt32(),
            _ => -1,
        };
        return new(func, domain, Int(m, "operation"), Int(m, "modifiedAttributeID"), Int(m, "modifyingAttributeID"),
            filter);
    }

    private static InvalidDataException Bad(string table, int id, string what) => new($"{table} {id}: {what}.");

    private sealed class NameBuffer
    {
        private readonly List<byte> bytes = [];

        public (int Start, int Length) Add(string name)
        {
            var start = bytes.Count;
            bytes.AddRange(Encoding.UTF8.GetBytes(name));
            return (start, bytes.Count - start);
        }

        public byte[] ToArray() => [.. bytes];
    }
}
