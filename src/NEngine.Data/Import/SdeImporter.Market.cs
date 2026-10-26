using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;

namespace NEngine.Data.Import;

public static partial class SdeImporter
{
    private static MarketGroupRow[] MarketGroups(ZipArchive zip, NameBuffer names, List<LocalizedNameRow> localized)
    {
        var rows = new List<MarketGroupRow>();
        foreach (var r in Rows(zip, "marketGroups").OrderBy(Id))
        {
            rows.Add(new(Id(r), Int(r, "parentGroupID")));
            AddLocalized(r, "name", SdeNameKind.MarketGroup, names, localized);
        }
        return [.. rows];
    }

    /// <summary>Import-time admission: never repair or infer official relationships at query time.</summary>
    internal static void ValidateMarket(IReadOnlyList<MarketGroupRow> nodes, IReadOnlyList<TypeMarketRow> members)
    {
        var parents = new Dictionary<int, int>();
        foreach (var node in nodes)
            if (node.MarketGroupId < 0 || node.ParentGroupId < -1
                || !parents.TryAdd(node.MarketGroupId, node.ParentGroupId))
                throw Bad("marketGroups", node.MarketGroupId, "invalid or duplicate market ID");
        foreach (var node in nodes)
            if (node.ParentGroupId >= 0 && !parents.ContainsKey(node.ParentGroupId))
                throw Bad("marketGroups", node.MarketGroupId, "orphan parentGroupID");
        var complete = new HashSet<int>();
        foreach (var node in nodes)
        {
            var path = new HashSet<int>();
            var id = node.MarketGroupId;
            while (id >= 0 && !complete.Contains(id))
            {
                if (!path.Add(id)) throw Bad("marketGroups", id, "cyclic parentGroupID");
                id = parents[id];
            }
            complete.UnionWith(path);
        }
        var types = new HashSet<int>();
        foreach (var member in members)
            if (!types.Add(member.TypeId) || !parents.ContainsKey(member.MarketGroupId))
                throw Bad("types", member.TypeId, "duplicate or orphan marketGroupID");
    }
}
