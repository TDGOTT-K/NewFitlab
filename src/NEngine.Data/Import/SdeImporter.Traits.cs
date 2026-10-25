using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace NEngine.Data.Import;

public static partial class SdeImporter
{
    private static void AddTraits(StaticTables tables, ZipArchive zip, HashSet<int> typeIds)
    {
        var buffer = new TraitBuffer(typeIds);
        foreach (var row in Rows(zip, "typeBonus").OrderBy(Id)) buffer.Add(row);
        buffer.CopyTo(tables);
    }

    internal sealed class TraitBuffer(HashSet<int> typeIds)
    {
        private readonly List<TypeTraitsRow> types = [];
        private readonly List<TraitSkillRow> skills = [];
        private readonly List<TraitBonusRow> bonuses = [];
        private readonly List<TraitTranslationRow> translations = [];
        private readonly NameBuffer text = new();
        private readonly HashSet<int> seen = [];

        public void Add(JsonElement row)
        {
            var id = Id(row);
            if (!typeIds.Contains(id)) throw Bad("typeBonus", id, "unknown type ID");
            if (!seen.Add(id)) throw Bad("typeBonus", id, "duplicate type ID");
            var roleStart = bonuses.Count;
            var roleCount = AddBonuses(row, "roleBonuses");
            var skillStart = skills.Count;
            var skillCount = -1;
            if (row.TryGetProperty("types", out var groups))
            {
                var skillIds = new HashSet<int>();
                foreach (var group in groups.EnumerateArray())
                {
                    var skillId = Id(group);
                    if (!typeIds.Contains(skillId)) throw Bad("typeBonus", id, "unknown skill type ID");
                    if (!skillIds.Add(skillId)) throw Bad("typeBonus", id, "duplicate skill group");
                    var start = bonuses.Count;
                    var count = AddBonuses(group, "_value");
                    if (count < 0) throw Bad("typeBonus", id, "skill group missing _value");
                    skills.Add(new(skillId, start, count));
                }
                skillCount = skills.Count - skillStart;
            }
            var miscStart = bonuses.Count;
            var miscCount = AddBonuses(row, "miscBonuses");
            var hasIcon = row.TryGetProperty("iconID", out var icon);
            types.Add(new(id, hasIcon ? icon.GetInt32() : 0, hasIcon,
                roleStart, roleCount, skillStart, skillCount, miscStart, miscCount));
        }

        private int AddBonuses(JsonElement row, string field)
        {
            if (!row.TryGetProperty(field, out var list)) return -1;
            var start = bonuses.Count;
            foreach (var bonus in list.EnumerateArray())
            {
                var flags = TraitBonusFields.None;
                if (bonus.TryGetProperty("bonus", out var value)) flags |= TraitBonusFields.Bonus;
                if (bonus.TryGetProperty("importance", out var importance)) flags |= TraitBonusFields.Importance;
                if (bonus.TryGetProperty("unitID", out var unit)) flags |= TraitBonusFields.Unit;
                if (bonus.TryGetProperty("isPositive", out var positive)) flags |= TraitBonusFields.IsPositive;
                var translationStart = translations.Count;
                var count = -1;
                if (bonus.TryGetProperty("bonusText", out var texts))
                {
                    foreach (var p in texts.EnumerateObject())
                    {
                        var (ls, ll) = text.Add(p.Name);
                        var (ts, tl) = text.Add(p.Value.GetString()!);
                        translations.Add(new(ls, ll, ts, tl));
                    }
                    count = translations.Count - translationStart;
                }
                bonuses.Add(new(value.ValueKind == JsonValueKind.Undefined ? 0 : value.GetDouble(),
                    importance.ValueKind == JsonValueKind.Undefined ? 0 : importance.GetInt32(),
                    unit.ValueKind == JsonValueKind.Undefined ? 0 : unit.GetInt32(),
                    positive.ValueKind != JsonValueKind.Undefined && positive.GetBoolean(),
                    flags, translationStart, count));
            }
            return bonuses.Count - start;
        }

        public void CopyTo(StaticTables tables)
        {
            tables.TypeTraits = types.OrderBy(t => t.TypeId).ToArray();
            tables.TraitSkills = [.. skills]; tables.TraitBonuses = [.. bonuses];
            tables.TraitTranslations = [.. translations]; tables.TraitBytes = text.ToArray();
        }
    }
}
