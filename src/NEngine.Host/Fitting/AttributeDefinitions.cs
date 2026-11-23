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
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, attribute.AttributeId,
            Source, "static-attribute-definition", CatalogAttributeProjection.Info(data, names, attribute),
            CatalogAttributeProjection.Definition(attribute));
    }
}
