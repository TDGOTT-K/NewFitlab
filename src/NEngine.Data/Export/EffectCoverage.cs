using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NEngine.Data.Export;

/// <summary>Compiler-supplied classification, independent of the JSON projection.</summary>
public enum EffectCoverageCategory { Generic, Handler, Runtime, Marker, Gap }

public enum EffectCoverageStatus { Implemented, NoStaticAttributeEffect, Unimplemented }

public sealed record EffectCoverageType(int TypeId, int CategoryId);

public sealed record EffectCoverageScope(int CategoryId, string Name, bool Included, string Reason);

public sealed record EffectCoverageEntry(int EffectId, string Name, EffectCoverageCategory Category,
    string Reason, IReadOnlyList<int> TypeIds)
{
    public EffectCoverageStatus Status { get; init; } = EffectCoverageStatus.Unimplemented;
}

/// <summary>Writes a reproducible inventory without making Data depend on the fitting compiler.</summary>
public static class EffectCoverageJson
{
    public static void Write(Stream output, StaticData data, IReadOnlyList<EffectCoverageEntry> entries,
        IReadOnlyList<EffectCoverageType> types, IReadOnlyList<EffectCoverageScope> scope)
    {
        using var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true, NewLine = "\n" });
        writer.WriteStartObject();
        writer.WriteNumber("schemaVersion", 1);
        writer.WriteNumber("build", data.Build);
        writer.WriteString("sourceSha256", data.SourceSha256);
        writer.WriteStartArray("scope");
        foreach (var category in scope.OrderBy(c => c.CategoryId))
        {
            writer.WriteStartObject();
            writer.WriteNumber("categoryId", category.CategoryId);
            writer.WriteString("name", category.Name);
            writer.WriteBoolean("included", category.Included);
            writer.WriteString("reason", category.Reason);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteStartArray("types");
        foreach (var type in types.OrderBy(t => t.TypeId))
        {
            writer.WriteStartObject();
            writer.WriteNumber("typeId", type.TypeId);
            writer.WriteNumber("categoryId", type.CategoryId);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteStartObject("counts");
        foreach (var status in Statuses)
        {
            var count = 0;
            foreach (var entry in entries) if (entry.Status == status) count++;
            writer.WriteNumber(Name(status), count);
        }
        writer.WriteEndObject();
        writer.WriteStartArray("effects");
        foreach (var entry in entries.OrderBy(e => e.Status)
            .ThenByDescending(e => e.Status == EffectCoverageStatus.Unimplemented ? e.TypeIds.Count : 0)
            .ThenBy(e => e.EffectId))
        {
            writer.WriteStartObject();
            writer.WriteNumber("effectId", entry.EffectId);
            writer.WriteString("name", entry.Name);
            writer.WriteString("category", Name(entry.Category));
            writer.WriteString("status", Name(entry.Status));
            writer.WriteString("reason", entry.Reason);
            writer.WriteStartArray("typeIds");
            foreach (var id in entry.TypeIds.Order()) writer.WriteNumberValue(id);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>Exact bytes also validate schema, provenance, reasons and deterministic ordering.</summary>
    public static bool IsFresh(Stream inventory, StaticData data, IReadOnlyList<EffectCoverageEntry> entries,
        IReadOnlyList<EffectCoverageType> types, IReadOnlyList<EffectCoverageScope> scope)
    {
        using var generated = new MemoryStream();
        Write(generated, data, entries, types, scope);
        generated.Position = 0;
        int expected;
        while ((expected = generated.ReadByte()) >= 0)
            if (inventory.ReadByte() != expected) return false;
        return inventory.ReadByte() == -1;
    }

    public static IReadOnlyList<EffectCoverageStatus> Statuses { get; } =
    [
        EffectCoverageStatus.Implemented, EffectCoverageStatus.NoStaticAttributeEffect,
        EffectCoverageStatus.Unimplemented,
    ];

    public static string Name(EffectCoverageStatus status) => status switch
    {
        EffectCoverageStatus.Implemented => "implemented",
        EffectCoverageStatus.NoStaticAttributeEffect => "no static attribute effect",
        EffectCoverageStatus.Unimplemented => "unimplemented",
        _ => throw new System.ArgumentOutOfRangeException(nameof(status)),
    };

    public static IReadOnlyList<EffectCoverageCategory> Categories { get; } =
    [
        EffectCoverageCategory.Generic, EffectCoverageCategory.Handler, EffectCoverageCategory.Runtime,
        EffectCoverageCategory.Marker, EffectCoverageCategory.Gap,
    ];

    public static string Name(EffectCoverageCategory category) => category.ToString().ToLowerInvariant();
}
