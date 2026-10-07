using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace NEngine.Data.Export;

/// <summary>Compiler-supplied classification, independent of the JSON projection.</summary>
public enum EffectCoverageCategory { Generic, Handler, Runtime, Marker, Gap }

public sealed record EffectCoverageEntry(int EffectId, string Name, EffectCoverageCategory Category,
    string Reason, IReadOnlyList<int> TypeIds);

/// <summary>Writes a reproducible inventory without making Data depend on the fitting compiler.</summary>
public static class EffectCoverageJson
{
    public static void Write(Stream output, StaticData data, IReadOnlyList<EffectCoverageEntry> entries)
    {
        using var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteNumber("build", data.Build);
        writer.WriteString("sourceSha256", data.SourceSha256);
        writer.WriteStartObject("counts");
        foreach (var category in Categories)
        {
            var count = 0;
            foreach (var entry in entries) if (entry.Category == category) count++;
            writer.WriteNumber(Name(category), count);
        }
        writer.WriteEndObject();
        writer.WriteStartArray("effects");
        foreach (var entry in entries)
        {
            writer.WriteStartObject();
            writer.WriteNumber("effectId", entry.EffectId);
            writer.WriteString("name", entry.Name);
            writer.WriteString("category", Name(entry.Category));
            writer.WriteString("reason", entry.Reason);
            writer.WriteStartArray("typeIds");
            foreach (var id in entry.TypeIds) writer.WriteNumberValue(id);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public static IReadOnlyList<EffectCoverageCategory> Categories { get; } =
    [
        EffectCoverageCategory.Generic, EffectCoverageCategory.Handler, EffectCoverageCategory.Runtime,
        EffectCoverageCategory.Marker, EffectCoverageCategory.Gap,
    ];

    public static string Name(EffectCoverageCategory category) => category.ToString().ToLowerInvariant();
}
