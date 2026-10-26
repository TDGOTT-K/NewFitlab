using System;
using System.Runtime.InteropServices;
using System.Text;

namespace NEngine.Data;

/// <summary>A present official description object, including an explicitly empty object.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TypeDescriptionRow(int TypeId, int TranslationStart, int TranslationCount);

/// <summary>One verbatim language/text pair. Zero TextLength is present, not missing.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct DescriptionTranslationRow(
    int LanguageStart, int LanguageLength, int TextStart, int TextLength);

public sealed partial class StaticData
{
    /// <summary>False means no description property, not an empty string or missing language.
    /// Type existence is admitted separately by the caller.</summary>
    public bool TryGetTypeDescription(int typeId, out TypeDescriptionRow row)
    {
        var index = Array.BinarySearch(t.TypeDescriptions, new(typeId, 0, 0), DescriptionComparer.Instance);
        row = index >= 0 ? t.TypeDescriptions[index] : default;
        return index >= 0;
    }

    public ReadOnlySpan<DescriptionTranslationRow> DescriptionTranslations(in TypeDescriptionRow row)
        => t.DescriptionTranslations.AsSpan(row.TranslationStart, row.TranslationCount);

    public string DescriptionLanguage(in DescriptionTranslationRow row)
        => Encoding.UTF8.GetString(t.DescriptionBytes.AsSpan(row.LanguageStart, row.LanguageLength));

    /// <summary>Raw official EVE markup, never decoded or promoted to trusted HTML.</summary>
    public string DescriptionText(in DescriptionTranslationRow row)
        => Encoding.UTF8.GetString(t.DescriptionBytes.AsSpan(row.TextStart, row.TextLength));

    private sealed class DescriptionComparer : System.Collections.Generic.IComparer<TypeDescriptionRow>
    {
        public static readonly DescriptionComparer Instance = new();
        public int Compare(TypeDescriptionRow x, TypeDescriptionRow y) => x.TypeId.CompareTo(y.TypeId);
    }
}
