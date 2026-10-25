using NEngine.Data;

namespace NEngine.Host.Fitting;

public sealed record TypeDescriptionRequest(string SchemaVersion, int TypeId);
public sealed record TypeDescriptionResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, int TypeId, string Source, string TextFormat,
    IReadOnlyDictionary<string, string>? Description);

/// <summary>Official source text only, separate from fitting metadata, traits and executable effects.</summary>
public sealed class TypeDescriptions(StaticData data)
{
    public const string Version = "type-description-v1";

    public TypeDescriptionResponse Describe(TypeDescriptionRequest request)
    {
        if (request.SchemaVersion != Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion '{Version}'.");
        if (request.TypeId < 0 || !data.TryGetType(request.TypeId, out _))
            throw RpcFault.InvalidParams($"Unknown typeId {request.TypeId}.");
        Dictionary<string, string>? description = null;
        if (data.TryGetTypeDescription(request.TypeId, out var row))
        {
            description = new(StringComparer.Ordinal);
            foreach (var translation in data.DescriptionTranslations(row))
                description.Add(data.DescriptionLanguage(translation), data.DescriptionText(translation));
        }
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, request.TypeId,
            "official-sde:types.description", "eve-markup", description);
    }
}
