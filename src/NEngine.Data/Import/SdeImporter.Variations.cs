using System.Collections.Generic;
using System.IO.Compression;
using System.Text.Json;

namespace NEngine.Data.Import;

public static partial class SdeImporter
{
    internal static TypeVariationRow Variation(JsonElement row)
    {
        var parent = Int(row, "variationParentTypeID");
        var metaGroup = Int(row, "metaGroupID");
        if (row.TryGetProperty("variationParentTypeID", out _) && parent < 0
            || row.TryGetProperty("metaGroupID", out _) && metaGroup < 0)
            throw Bad("types", Id(row), "variation IDs must be nonnegative when declared");
        return new(Id(row), parent, metaGroup);
    }

    private static HashSet<int> MetaGroups(ZipArchive zip, NameBuffer names, List<LocalizedNameRow> localized)
    {
        var ids = new HashSet<int>();
        foreach (var row in Rows(zip, "metaGroups"))
        {
            var id = Id(row);
            AdmitMetaGroup(ids, id);
            AddLocalized(row, "name", SdeNameKind.MetaGroup, names, localized);
        }
        return ids;
    }

    internal static void AdmitMetaGroup(HashSet<int> ids, int id)
    {
        if (id < 0 || !ids.Add(id)) throw Bad("metaGroups", id, "invalid or duplicate meta-group ID");
    }

    // Validate raw references at import; never infer a parent, meta group or replacement family at query time.
    internal static void ValidateVariations(IReadOnlyList<TypeVariationRow> rows, HashSet<int> typeIds,
        HashSet<int> metaGroupIds)
    {
        var seen = new HashSet<int>();
        foreach (var row in rows)
        {
            if (!typeIds.Contains(row.TypeId) || !seen.Add(row.TypeId))
                throw Bad("types", row.TypeId, "unknown or duplicate variation type ID");
            if (row.ParentTypeId < -1 || row.ParentTypeId >= 0 && !typeIds.Contains(row.ParentTypeId))
                throw Bad("types", row.TypeId, "unknown variationParentTypeID");
            if (row.MetaGroupId < -1 || row.MetaGroupId >= 0 && !metaGroupIds.Contains(row.MetaGroupId))
                throw Bad("types", row.TypeId, "unknown metaGroupID");
        }
    }
}
