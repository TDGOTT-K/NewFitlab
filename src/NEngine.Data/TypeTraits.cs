using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace NEngine.Data;

/// <summary>A present typeBonus row. Collection count -1 means absent; zero means explicitly empty.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TypeTraitsRow(int TypeId, int IconId, bool HasIcon,
    int RoleStart, int RoleCount, int SkillStart, int SkillCount, int MiscStart, int MiscCount);

/// <summary>One source types entry, in declaration order. BonusCount zero retains an empty skill group.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TraitSkillRow(int SkillTypeId, int BonusStart, int BonusCount);

[Flags]
public enum TraitBonusFields : byte { None = 0, Bonus = 1, Importance = 2, Unit = 4, IsPositive = 8 }

/// <summary>Optional scalar presence is independent of its value. TranslationCount -1 means no bonusText.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TraitBonusRow(double Bonus, int Importance, int UnitId, bool IsPositive,
    TraitBonusFields Fields, int TranslationStart, int TranslationCount);

/// <summary>All actual source languages, independent of the name-language enum; text is verbatim markup.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TraitTranslationRow(int LanguageStart, int LanguageLength, int TextStart, int TextLength);

public sealed partial class StaticData
{
    /// <summary>False means no typeBonus row, not an empty row. Caller admits type existence separately.</summary>
    public bool TryGetTypeTraits(int typeId, out TypeTraitsRow row)
    {
        var index = Array.BinarySearch(t.TypeTraits, new(typeId, 0, false, 0, 0, 0, 0, 0, 0),
            TraitsComparer.Instance);
        row = index >= 0 ? t.TypeTraits[index] : default;
        return index >= 0;
    }

    public ReadOnlySpan<TraitSkillRow> TraitSkills(in TypeTraitsRow row)
        => t.TraitSkills.AsSpan(row.SkillStart, row.SkillCount);

    public ReadOnlySpan<TraitBonusRow> TraitBonuses(int start, int count) => t.TraitBonuses.AsSpan(start, count);

    public ReadOnlySpan<TraitTranslationRow> TraitTranslations(in TraitBonusRow row)
        => t.TraitTranslations.AsSpan(row.TranslationStart, row.TranslationCount);

    public string TraitLanguage(in TraitTranslationRow row)
        => Encoding.UTF8.GetString(t.TraitBytes.AsSpan(row.LanguageStart, row.LanguageLength));

    public string TraitText(in TraitTranslationRow row)
        => Encoding.UTF8.GetString(t.TraitBytes.AsSpan(row.TextStart, row.TextLength));

    private sealed class TraitsComparer : IComparer<TypeTraitsRow>
    {
        public static readonly TraitsComparer Instance = new();
        public int Compare(TypeTraitsRow x, TypeTraitsRow y) => x.TypeId.CompareTo(y.TypeId);
    }
}
