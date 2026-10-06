namespace NEngine.Dogma.Import;

/// <summary>Cold numeric projection of a frozen camelCase DogmaGraph. Metadata stays in the source document.</summary>
public static class FrozenGraphAdapter
{
    /// <summary>Read wire shape; the existing graph compiler validates numeric structure and ordered roots.</summary>
    public static AttributeGraph Read(string json) => FrozenGraphJson.Read(json);
}
