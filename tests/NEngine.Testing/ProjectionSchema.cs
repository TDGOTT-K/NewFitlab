namespace NEngine.Testing;

public enum ScalarKind : byte { Int64, DoubleBits, Text, Boolean }
public enum CollectionOrder : byte { Sequence, ByIdentity }
public sealed record FieldDefinition(string Name, ScalarKind Kind);

/// <summary>Required fields are shared by both adapters; dropping the same field on both sides cannot pass.</summary>
public sealed class RecordSchema
{
    private readonly Dictionary<string, ScalarKind> fields;
    public RecordSchema(params FieldDefinition[] fields)
    {
        this.fields = new(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            ArgumentException.ThrowIfNullOrEmpty(field.Name);
            if (!Enum.IsDefined(field.Kind) || !this.fields.TryAdd(field.Name, field.Kind))
                throw new ArgumentException("Duplicate field or invalid scalar kind: " + field.Name);
        }
        if (fields.Length == 0) throw new ArgumentException("A projected record needs at least one field.");
    }

    internal void Validate(RecordProjection record, string path)
    {
        foreach (var field in fields)
        {
            if (!record.Values.TryGetValue(field.Key, out var value))
                throw new ProjectionContractException(path + "." + field.Key, "missing required field");
            if (value.Kind != field.Value)
                throw new ProjectionContractException(path + "." + field.Key, "wrong scalar kind");
        }
        foreach (var field in record.Values)
            if (!fields.ContainsKey(field.Key))
                throw new ProjectionContractException(path + "." + field.Key, "undeclared field");
    }

    internal string Identity => string.Join(";", fields.OrderBy(f => f.Key, StringComparer.Ordinal)
        .Select(f => f.Key.Length + ":" + f.Key + ":" + f.Value));
}

public sealed record CollectionDefinition(string Name, RecordSchema Record, CollectionOrder Order);

public sealed class ProjectionSchema
{
    public string Id { get; }
    public RecordSchema State { get; }
    internal SortedDictionary<string, CollectionDefinition> Collections { get; } = new(StringComparer.Ordinal);

    public ProjectionSchema(string id, RecordSchema state, params CollectionDefinition[] collections)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        Id = id;
        State = state;
        foreach (var collection in collections)
        {
            ArgumentException.ThrowIfNullOrEmpty(collection.Name);
            if (!Enum.IsDefined(collection.Order) || !Collections.TryAdd(collection.Name, collection))
                throw new ArgumentException("Duplicate collection or invalid ordering: " + collection.Name);
        }
    }

    internal string Identity => Id.Length + ":" + Id + "|" + State.Identity + "|" +
        string.Join("|", Collections.Select(p => p.Key.Length + ":" + p.Key + ":" + p.Value.Order
            + ":" + p.Value.Record.Identity));
}

public sealed class ProjectionContractException(string path, string reason) : Exception(path + ": " + reason)
{
    public string Path { get; } = path;
}
