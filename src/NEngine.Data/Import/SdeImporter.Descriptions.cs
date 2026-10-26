using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace NEngine.Data.Import;

public static partial class SdeImporter
{
    // Separate storage keeps existing name offsets/bytes and all numeric tables unchanged.
    internal sealed class DescriptionBuffer
    {
        public List<TypeDescriptionRow> Types { get; } = [];
        public List<DescriptionTranslationRow> Translations { get; } = [];
        private readonly NameBuffer text = new();

        public byte[] Bytes() => text.ToArray();

        public void Add(JsonElement type)
        {
            if (!type.TryGetProperty("description", out var description)) return;
            var start = Translations.Count;
            // Preserve every source language, independently of the catalog's name-language enum.
            foreach (var property in description.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                var (languageStart, languageLength) = text.Add(property.Name);
                var (textStart, textLength) = text.Add(property.Value.GetString()!);
                Translations.Add(new(languageStart, languageLength, textStart, textLength));
            }
            Types.Add(new(Id(type), start, Translations.Count - start));
        }
    }
}
