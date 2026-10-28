using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record MutationCatalogRequest(string SchemaVersion, int BaseTypeId);
public sealed record MutationCatalogResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Source, string Semantics, CatalogTypeSummary Base,
    IReadOnlyList<CatalogMutationOption> Options);
public sealed record CatalogMutationOption(CatalogTypeSummary Mutaplasmid, CatalogTypeSummary Result,
    string Status, IReadOnlyList<CatalogMutationAttribute> Attributes);
public sealed record CatalogMutationAttribute(int AttributeId, CatalogAttributeInfo? Info,
    CatalogMutationDefinition? Definition, double MultiplierMin, double MultiplierMax,
    double? BaseValue, double? Minimum, double? Maximum);
public sealed record CatalogMutationDefinition(double DefaultValue, bool Stackable, bool HighIsGood,
    int? MinAttributeId, int? MaxAttributeId);

/// <summary>Read-only projection of locked SDE identities and existing Dogma raw-roll intervals.</summary>
public sealed class MutationCatalog(StaticData data)
{
    public const string Version = "mutation-catalog-v1";
    public const string Source = "official-sde:dynamicItemAttributes+typeDogma+dogmaAttributes";
    private readonly CatalogNames names = new(data);

    public MutationCatalogResponse Describe(MutationCatalogRequest request)
    {
        if (request.SchemaVersion != Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion '{Version}'.");
        if (request.BaseTypeId < 0 || !data.TryGetType(request.BaseTypeId, out var basis))
            throw RpcFault.InvalidParams($"Unknown baseTypeId {request.BaseTypeId}.");
        var pairs = FitMutationCatalog.ForBase(data, basis);
        var options = new CatalogMutationOption[pairs.Count];
        for (var i = 0; i < pairs.Count; i++)
        {
            var pair = pairs[i];
            var attributes = new CatalogMutationAttribute[pair.Attributes.Count];
            for (var j = 0; j < attributes.Length; j++) attributes[j] = Attribute(pair.Attributes[j]);
            options[i] = new(Summary(data.Type(pair.MutaplasmidTypeId)), Summary(data.Type(pair.ResultTypeId)),
                pair.HasCompleteBaseAttributes ? "available" : "missingBaseAttribute", attributes);
        }
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256,
            Source, "native-absolute-before-fitting", Summary(basis), options);
    }

    private CatalogMutationAttribute Attribute(FitMutationRollRange range)
    {
        CatalogAttributeInfo? info = null;
        CatalogMutationDefinition? definition = null;
        if (data.TryGetAttribute(range.AttributeId, out var attribute))
        {
            var unitId = Reference(attribute.UnitId);
            var unit = unitId is { } id ? new CatalogUnitInfo(names.Get(SdeNameKind.Unit, id)) : null;
            info = new(data.Name(attribute), names.Get(SdeNameKind.Attribute, range.AttributeId), unitId, unit);
            definition = new(attribute.DefaultValue, attribute.Stackable, attribute.HighIsGood,
                Reference(attribute.MinAttributeId), Reference(attribute.MaxAttributeId));
        }
        return new(range.AttributeId, info, definition, range.MultiplierMin, range.MultiplierMax,
            range.BaseValue, range.Minimum, range.Maximum);
    }

    private static int? Reference(int id) => id < 0 ? null : id;

    private CatalogTypeSummary Summary(in TypeRow type)
        => new(type.TypeId, data.Name(type), type.GroupId, type.CategoryId, type.Published,
            names.Get(SdeNameKind.Type, type.TypeId), names.Get(SdeNameKind.Group, type.GroupId),
            names.Get(SdeNameKind.Category, type.CategoryId));
}
