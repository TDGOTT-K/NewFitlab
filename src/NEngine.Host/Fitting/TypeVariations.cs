using NEngine.Data;

namespace NEngine.Host.Fitting;

public sealed record TypeVariationsRequest(string SchemaVersion, int TypeId, bool PublishedOnly = true);
public sealed record TypeVariationsResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Source, string Semantics, CatalogVariation Selected,
    CatalogVariation? Parent, IReadOnlyList<CatalogVariation> Children);
public sealed record CatalogVariation(CatalogTypeSummary Type, int? VariationParentTypeId, CatalogMetaGroup? MetaGroup);
public sealed record CatalogMetaGroup(int MetaGroupId, IReadOnlyDictionary<string, string> Names);

/// <summary>Only declared immediate relationships. No canonical root, compatibility or replacement inference.</summary>
public sealed class TypeVariations
{
    public const string Version = "type-variations-v1";
    public const string Source = "official-sde:types.variationParentTypeID+types.metaGroupID+metaGroups";
    private readonly StaticData data;
    private readonly FittingCatalog catalog;
    private readonly CatalogNames names;
    private readonly Dictionary<int, List<int>> children = [];

    public TypeVariations(StaticData data, FittingCatalog catalog)
    {
        this.data = data; this.catalog = catalog; names = new(data);
        // Imported rows are sorted by type ID; each direct-child list preserves that order.
        foreach (var row in data.TypeVariations)
        {
            if (row.ParentTypeId < 0) continue;
            if (!children.TryGetValue(row.ParentTypeId, out var list))
                children.Add(row.ParentTypeId, list = []);
            list.Add(row.TypeId);
        }
    }

    public TypeVariationsResponse Describe(TypeVariationsRequest request)
    {
        if (request.SchemaVersion != Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion '{Version}'.");
        if (request.TypeId < 0 || !data.TryGetType(request.TypeId, out var type))
            throw RpcFault.InvalidParams($"Unknown typeId {request.TypeId}.");
        var selected = Project(type);
        var parent = selected.VariationParentTypeId is { } id ? Project(data.Type(id)) : null;
        var result = new List<CatalogVariation>();
        if (children.TryGetValue(request.TypeId, out var list))
            foreach (var childId in list)
            {
                var child = data.Type(childId);
                if (!request.PublishedOnly || child.Published) result.Add(Project(child));
            }
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, Source,
            "declared-direct-variations", selected, parent, result);
    }

    private CatalogVariation Project(in TypeRow type)
    {
        if (!data.TryGetTypeVariation(type.TypeId, out var row)) return new(catalog.Summary(type), null, null);
        return new(catalog.Summary(type), row.ParentTypeId < 0 ? null : row.ParentTypeId,
            row.MetaGroupId < 0 ? null : new(row.MetaGroupId, names.Get(SdeNameKind.MetaGroup, row.MetaGroupId)));
    }
}
