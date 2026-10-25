using NEngine.Data;

namespace NEngine.Host.Fitting;

public sealed record MarketGroupsRequest(string SchemaVersion);
public sealed record MarketMembershipRequest(string SchemaVersion, IReadOnlyList<int> TypeIds);
public sealed record MarketNode(int MarketGroupId, int? ParentGroupId, IReadOnlyDictionary<string, string> Names);
public sealed record MarketMembership(int TypeId, string Status, int? MarketGroupId);
public sealed record MarketGroupsResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, IReadOnlyList<MarketNode> Nodes);
public sealed record MarketMembershipResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, IReadOnlyList<MarketMembership> Types);

/// <summary>Official market identity, separate from fitting groups/categories and GUI canonical paths.</summary>
public sealed class MarketTaxonomy(StaticData data)
{
    public const string Version = "market-taxonomy-v1";
    public const int MaxTypeIds = 500;

    public MarketGroupsResponse Groups(MarketGroupsRequest request)
    {
        CheckVersion(request.SchemaVersion);
        var names = new CatalogNames(data);
        var nodes = new MarketNode[data.MarketGroups.Length];
        for (var i = 0; i < nodes.Length; i++)
        {
            var node = data.MarketGroups[i];
            nodes[i] = new(node.MarketGroupId, node.ParentGroupId < 0 ? null : node.ParentGroupId,
                names.Get(SdeNameKind.MarketGroup, node.MarketGroupId));
        }
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, nodes);
    }

    public MarketMembershipResponse Membership(MarketMembershipRequest request)
    {
        CheckVersion(request.SchemaVersion);
        if (request.TypeIds.Count > MaxTypeIds)
            throw RpcFault.InvalidParams($"typeIds must contain at most {MaxTypeIds} unique IDs.");
        var seen = new HashSet<int>();
        var rows = new MarketMembership[request.TypeIds.Count];
        for (var i = 0; i < rows.Length; i++)
        {
            var id = request.TypeIds[i];
            if (id < 0 || !seen.Add(id)) throw RpcFault.InvalidParams("typeIds must be unique nonnegative IDs.");
            rows[i] = !data.TryGetType(id, out _) ? new(id, "unknownType", null)
                : data.TryGetTypeMarketGroup(id, out var market) ? new(id, "member", market)
                : new(id, "noMarketGroup", null);
        }
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, rows);
    }

    private static void CheckVersion(string version)
    {
        if (version != Version) throw RpcFault.InvalidParams($"Expected schemaVersion '{Version}'.");
    }
}
