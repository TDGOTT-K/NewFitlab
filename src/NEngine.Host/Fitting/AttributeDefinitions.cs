using NEngine.Data;

namespace NEngine.Host.Fitting;

public sealed record AttributeInfoRequest(string SchemaVersion, int AttributeId);
public sealed record AttributeInfoResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, int AttributeId, string Source, string Semantics, CatalogAttributeInfo Info,
    CatalogAttributeDefinition Definition);
public sealed record CatalogAttributeDefinition(double DefaultValue, bool Stackable, bool HighIsGood,
    int? MinAttributeId, int? MaxAttributeId);

/// <summary>Raw imported definitions, not fitted values, evaluated bounds or mutation-specific preferences.</summary>
public sealed class AttributeDefinitions(StaticData data)
{
    public const string Version = "attribute-info-v1";
    public const string Source = "official-sde:dogmaAttributes+dogmaUnits";
    private readonly CatalogNames names = new(data);

    public AttributeInfoResponse Describe(AttributeInfoRequest request)
    {
        if (request.SchemaVersion != Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion '{Version}'.");
        if (request.AttributeId < 0 || !data.TryGetAttribute(request.AttributeId, out var attribute))
            throw RpcFault.InvalidParams($"Unknown attributeId {request.AttributeId}.");
        var unitId = Reference(attribute.UnitId);
        var unit = unitId is { } id ? new CatalogUnitInfo(names.Get(SdeNameKind.Unit, id)) : null;
        var info = new CatalogAttributeInfo(data.Name(attribute),
            names.Get(SdeNameKind.Attribute, attribute.AttributeId), unitId, unit);
        var definition = new CatalogAttributeDefinition(attribute.DefaultValue, attribute.Stackable,
            attribute.HighIsGood, Reference(attribute.MinAttributeId), Reference(attribute.MaxAttributeId));
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, attribute.AttributeId,
            Source, "static-attribute-definition", info, definition);
    }

    // Imported negative sentinels mean no declaration. Zero/nonnegative IDs remain raw references.
    private static int? Reference(int id) => id < 0 ? null : id;
}
