using NEngine.Data;

namespace NEngine.Host.Fitting;

public sealed record MutationCatalogV2Response(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, string Source, string Semantics, CatalogTypeSummary Base,
    IReadOnlyList<CatalogMutationV2Option> Options);
public sealed record CatalogMutationV2Option(CatalogTypeSummary Mutaplasmid, CatalogTypeSummary Result,
    string Status, IReadOnlyList<CatalogMutationV2Attribute> Attributes);
public sealed record CatalogMutationV2Attribute(int AttributeId, CatalogAttributeInfo? Info,
    CatalogMutationDefinition? Definition, double MultiplierMin, double MultiplierMax,
    double? BaseValue, double? Minimum, double? Maximum, bool? SourceHighIsGoodOverride);

/// <summary>Adds only the optional official range declaration, never an effective roll preference.</summary>
public sealed class MutationCatalogV2(StaticData data)
{
    public const string Version = "mutation-catalog-v2";
    private readonly MutationCatalog catalog = new(data);

    public MutationCatalogV2Response Describe(MutationCatalogRequest request)
    {
        if (request.SchemaVersion != Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion '{Version}'.");
        var original = catalog.Describe(request with { SchemaVersion = MutationCatalog.Version });
        var options = new CatalogMutationV2Option[original.Options.Count];
        for (var i = 0; i < options.Length; i++)
        {
            var option = original.Options[i];
            var attributes = new CatalogMutationV2Attribute[option.Attributes.Count];
            for (var j = 0; j < attributes.Length; j++)
            {
                var attribute = option.Attributes[j];
                attributes[j] = new(attribute.AttributeId, attribute.Info, attribute.Definition,
                    attribute.MultiplierMin, attribute.MultiplierMax, attribute.BaseValue,
                    attribute.Minimum, attribute.Maximum,
                    data.MutaHighIsGoodOverride(option.Mutaplasmid.TypeId, attribute.AttributeId));
            }
            options[i] = new(option.Mutaplasmid, option.Result, option.Status, attributes);
        }
        return new(Version, original.EngineVersion, original.DataBuild, original.DataSourceSha256,
            original.Source, original.Semantics, original.Base, options);
    }
}
